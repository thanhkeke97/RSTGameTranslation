using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BergamotTranslatorSharp;

namespace RSTGameTranslation
{
    /// <summary>
    /// Offline translation with Firefox Translations (Bergamot) models, run in-process through
    /// BergamotTranslatorSharp. No API key, no rate limit: ~10 ms per sentence for a direct pair,
    /// ~20 ms through English. Accepts the same request JSON as the other services and answers in
    /// the Google/Yandex "translations" format; ##|||## pieces are translated separately in one batch.
    ///
    /// One engine is kept loaded (~220 MB for one model, ~630 MB for two chained through English)
    /// and replaced when the language pair changes. The native engine crashes the whole process
    /// when one instance is used from two threads at once, so every call goes through a lock.
    /// </summary>
    public class FirefoxTranslationService : ITranslationService
    {
        public const string ServiceName = "Firefox Translations";

        private const string Separator = "##|||##";

        private static readonly object _engineLock = new object();
        private static BlockingService? _engine;
        private static string? _engineKey;

        public async Task<string?> TranslateAsync(string jsonData, string prompt)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(jsonData);
                JsonElement root = doc.RootElement;

                string sourceSetting = root.TryGetProperty("source_language", out JsonElement s)
                    ? s.GetString() ?? ConfigManager.Instance.GetSourceLanguage()
                    : ConfigManager.Instance.GetSourceLanguage();
                string targetSetting = root.TryGetProperty("target_language", out JsonElement t)
                    ? t.GetString() ?? ConfigManager.Instance.GetTargetLanguage()
                    : ConfigManager.Instance.GetTargetLanguage();

                // (id, text) of each block
                var blocks = new List<(string Id, string Text)>();
                if (root.TryGetProperty("text_blocks", out JsonElement textBlocks))
                {
                    foreach (JsonElement block in textBlocks.EnumerateArray())
                    {
                        string text = block.TryGetProperty("text", out JsonElement te) ? te.GetString() ?? "" : "";
                        string id = block.TryGetProperty("id", out JsonElement ie) ? ie.GetString() ?? "" : "";
                        if (!string.IsNullOrWhiteSpace(text))
                            blocks.Add((id, text));
                    }
                }

                string? target = FirefoxTranslationModels.ToFirefoxCode(targetSetting);
                string? source = ResolveSource(sourceSetting, blocks.Select(b => b.Text));
                if (source == null || target == null)
                {
                    LanguageCatalog.WarnUnsupported(ServiceName, source == null ? sourceSetting : null, target == null ? targetSetting : null);
                    return null;
                }

                // Every ##|||## piece of every block, translated in one batch
                var pieces = new List<string>();
                var layout = new List<int[]>(); // per block: index into pieces, or -1 for an empty piece
                foreach (var (_, text) in blocks)
                {
                    string[] parts = text.Split(Separator);
                    var map = new int[parts.Length];
                    for (int i = 0; i < parts.Length; i++)
                    {
                        if (string.IsNullOrWhiteSpace(parts[i]))
                        {
                            map[i] = -1;
                        }
                        else
                        {
                            map[i] = pieces.Count;
                            pieces.Add(parts[i].Trim());
                        }
                    }
                    layout.Add(map);
                }

                string[]? translated = pieces.Count == 0
                    ? Array.Empty<string>()
                    : await Task.Run(() => TranslateBatch(pieces, source, target));
                if (translated == null)
                    return null;

                using var memoryStream = new MemoryStream();
                // Unescaped non-ASCII text keeps the translation log readable
                var writerOptions = new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
                using (var writer = new Utf8JsonWriter(memoryStream, writerOptions))
                {
                    writer.WriteStartObject();
                    if (root.TryGetProperty("metadata", out JsonElement metadata))
                    {
                        writer.WritePropertyName("metadata");
                        metadata.WriteTo(writer);
                    }
                    writer.WritePropertyName("translations");
                    writer.WriteStartArray();
                    for (int b = 0; b < blocks.Count; b++)
                    {
                        string[] parts = blocks[b].Text.Split(Separator);
                        int[] map = layout[b];
                        var rebuilt = new string[parts.Length];
                        for (int i = 0; i < parts.Length; i++)
                        {
                            rebuilt[i] = map[i] >= 0 && map[i] < translated.Length && !string.IsNullOrWhiteSpace(translated[map[i]])
                                ? translated[map[i]]
                                : parts[i];
                        }

                        writer.WriteStartObject();
                        writer.WriteString("id", blocks[b].Id);
                        writer.WriteString("original_text", blocks[b].Text);
                        writer.WriteString("translated_text", string.Join(Separator, rebuilt));
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                    writer.WriteEndObject();
                }

                TranslationErrorNotifier.Reset(ServiceName);
                return Encoding.UTF8.GetString(memoryStream.ToArray());
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firefox Translations] Error: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// The Firefox code of the source language. Bergamot has no language detection: with
        /// auto-detect, Japanese/Korean/Chinese are recognised from the script and Latin-script
        /// text is taken as English; anything else needs the source language set.
        /// </summary>
        private static string? ResolveSource(string sourceSetting, IEnumerable<string> texts)
        {
            if (!LanguageCatalog.IsAuto(sourceSetting))
                return FirefoxTranslationModels.ToFirefoxCode(sourceSetting);

            var list = texts.ToList();
            string guess = LanguageCatalog.ResolveForText(sourceSetting, list);
            if (!LanguageCatalog.IsAuto(guess))
                return FirefoxTranslationModels.ToFirefoxCode(guess);

            int letters = 0, latin = 0;
            foreach (string text in list)
            {
                foreach (char c in text)
                {
                    if (!char.IsLetter(c))
                        continue;
                    letters++;
                    if (c < 0x250)
                        latin++;
                }
            }
            return letters > 0 && latin * 10 >= letters * 9 ? "en" : null;
        }

        // Runs on a pool thread; the engine is used by one thread at a time
        private static string[]? TranslateBatch(List<string> texts, string source, string target)
        {
            List<FirefoxTranslationModels.Pair> chain = FirefoxTranslationModels.ResolveChain(source, target);
            if (chain.Count == 0)
                return texts.ToArray(); // same language

            var missing = chain.Where(p => !FirefoxTranslationModels.IsInstalled(p)).ToList();
            if (missing.Count > 0)
            {
                Console.WriteLine($"[Firefox Translations] Model not downloaded: {string.Join(", ", missing)}");
                TranslationErrorNotifier.ShowOnce(ServiceName,
                    string.Format(LocalizationManager.Instance.Strings["Msg_FirefoxModelMissing"], string.Join(", ", missing)),
                    LocalizationManager.Instance.Strings["Title_FirefoxTranslations"]);
                return null;
            }

            string[] configPaths = chain.Select(FirefoxTranslationModels.GetConfigPath).ToArray();
            lock (_engineLock)
            {
                try
                {
                    BlockingService engine = GetEngine(configPaths);
                    var timer = System.Diagnostics.Stopwatch.StartNew();
                    string[] result = engine.Translate(texts);
                    Console.WriteLine($"[Firefox Translations] {texts.Count} piece(s) {string.Join(" → ", chain)} in {timer.ElapsedMilliseconds} ms");
                    return result;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Firefox Translations] Translation failed: {ex.Message}");
                    UnloadLocked();
                    TranslationErrorNotifier.ShowOnce(ServiceName,
                        string.Format(LocalizationManager.Instance.Strings["Msg_FirefoxEngineFailed"], ex.Message),
                        LocalizationManager.Instance.Strings["Title_FirefoxTranslations"]);
                    return null;
                }
            }
        }

        // Caller holds _engineLock
        private static BlockingService GetEngine(string[] configPaths)
        {
            string key = string.Join("|", configPaths);
            if (_engine != null && _engineKey == key)
                return _engine;

            UnloadLocked();
            var timer = System.Diagnostics.Stopwatch.StartNew();
            _engine = new BlockingService(configPaths);
            _engineKey = key;
            Console.WriteLine($"[Firefox Translations] Loaded {configPaths.Length} model(s) in {timer.ElapsedMilliseconds} ms");
            return _engine;
        }

        private static void UnloadLocked()
        {
            if (_engine == null)
                return;
            try { _engine.Dispose(); } catch (Exception ex) { Console.WriteLine($"[Firefox Translations] Dispose failed: {ex.Message}"); }
            _engine = null;
            _engineKey = null;
            Console.WriteLine("[Firefox Translations] Engine unloaded");
        }

        /// <summary>Free the loaded models (another service was chosen, or a model is being replaced).</summary>
        public static void Unload()
        {
            lock (_engineLock)
            {
                UnloadLocked();
            }
        }

        /// <summary>
        /// Load the models for the current languages ahead of the first translation (on Start).
        /// Does nothing when they are not downloaded. Never throws.
        /// </summary>
        public static Task PreloadAsync()
        {
            return Task.Run(() =>
            {
                try
                {
                    string? source = FirefoxTranslationModels.ToFirefoxCode(ConfigManager.Instance.GetSourceLanguage());
                    string? target = FirefoxTranslationModels.ToFirefoxCode(ConfigManager.Instance.GetTargetLanguage());
                    if (source == null || target == null)
                        return;
                    var chain = FirefoxTranslationModels.ResolveChain(source, target);
                    if (chain.Count == 0 || !chain.All(FirefoxTranslationModels.IsInstalled))
                        return;
                    lock (_engineLock)
                    {
                        BlockingService engine = GetEngine(chain.Select(FirefoxTranslationModels.GetConfigPath).ToArray());
                        // The first translation of a loaded engine takes ~100 ms more (buffers are set up);
                        // pay that here instead of on the first line of the game
                        engine.Translate("Hello.");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[Firefox Translations] Preload failed: {ex.Message}");
                }
            });
        }
    }
}
