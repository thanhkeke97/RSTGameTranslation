using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace RSTGameTranslation
{
    /// <summary>
    /// The Firefox Translations (Bergamot) models: the catalog Firefox itself downloads from (Mozilla's
    /// Remote Settings), the language-pair chain a translation needs, and the models installed locally.
    ///
    /// Every model has English on one side, so a pair without English (ja→vi) is translated through
    /// English with two models (ja→en, en→vi). Each model is three files (model, lexical shortlist,
    /// vocabulary), ~20-60 MB, stored raw (not gzipped) in &lt;app&gt;/FirefoxTranslations/&lt;from&gt;-&lt;to&gt;/
    /// together with a generated config.yml and a manifest of the installed version.
    /// </summary>
    public static class FirefoxTranslationModels
    {
        private const string RecordsUrl =
            "https://firefox.settings.services.mozilla.com/v1/buckets/main/collections/translations-models/records";
        private const string ServerInfoUrl = "https://firefox.settings.services.mozilla.com/v1/";
        private const string DefaultAttachmentsBaseUrl = "https://firefox-settings-attachments.cdn.mozilla.net/";

        // Records for Firefox on desktop, release channel. Others are for Android only or for
        // Nightly/Beta (pre-release models); unknown expressions are skipped to be safe.
        private const string DesktopOrPrereleaseFilter = "env.appinfo.OS != 'Android' || env.channel != 'release'";

        private const string ConfigFileName = "config.yml";
        private const string ManifestFileName = "manifest.json";
        private const string CatalogCacheFileName = "catalog.json";

        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        private static readonly SemaphoreSlim _catalogLock = new SemaphoreSlim(1, 1);
        private static Dictionary<string, PairModel>? _catalog;

        public sealed record ModelFile(string FileType, string Name, string Location, long Size, string Hash);

        /// <summary>The newest release model of one direction (from → to), with its files.</summary>
        public sealed record PairModel(string From, string To, string Version, IReadOnlyList<ModelFile> Files)
        {
            public long TotalSize => Files.Sum(f => f.Size);
        }

        /// <summary>One direction of a translation chain, in Firefox language codes.</summary>
        public readonly record struct Pair(string From, string To)
        {
            public override string ToString() => $"{From}-{To}";
        }

        public static string GetModelRoot() =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "FirefoxTranslations");

        private static string GetPairDirectory(Pair pair) => Path.Combine(GetModelRoot(), pair.ToString());

        public static string GetConfigPath(Pair pair) => Path.Combine(GetPairDirectory(pair), ConfigFileName);

        // ----- Language codes -----

        /// <summary>
        /// Firefox code for an app language code (zh-CN → zh-Hans, iw → he, no → nb); null for
        /// auto-detect. Whether a model exists for it is up to the catalog.
        /// </summary>
        public static string? ToFirefoxCode(string? language)
        {
            if (LanguageCatalog.IsAuto(language))
                return null;
            string code = LanguageCatalog.Find(language)?.Code ?? language ?? "";
            return code switch
            {
                "zh-CN" => "zh-Hans",
                "zh-TW" => "zh-Hant",
                "iw" => "he",
                "no" => "nb",
                "jw" => "jv",
                _ => code
            };
        }

        /// <summary>
        /// The models needed to translate from → to: one when either side is English, two through
        /// English otherwise, none when both are the same language.
        /// </summary>
        public static List<Pair> ResolveChain(string from, string to)
        {
            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
                return new List<Pair>();
            if (from == "en" || to == "en")
                return new List<Pair> { new Pair(from, to) };
            return new List<Pair> { new Pair(from, "en"), new Pair("en", to) };
        }

        // ----- Installed models -----

        public static bool IsInstalled(Pair pair) => ReadInstalledVersion(pair) != null;

        /// <summary>The installed model version of a pair, or null when it is missing or incomplete.</summary>
        public static string? ReadInstalledVersion(Pair pair)
        {
            try
            {
                string dir = GetPairDirectory(pair);
                string manifestPath = Path.Combine(dir, ManifestFileName);
                if (!File.Exists(manifestPath) || !File.Exists(Path.Combine(dir, ConfigFileName)))
                    return null;

                using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                JsonElement root = doc.RootElement;
                foreach (JsonElement file in root.GetProperty("files").EnumerateArray())
                {
                    string name = file.GetProperty("name").GetString() ?? "";
                    long size = file.GetProperty("size").GetInt64();
                    var info = new FileInfo(Path.Combine(dir, name));
                    if (!info.Exists || info.Length != size)
                        return null;
                }
                return root.GetProperty("version").GetString();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Firefox Translations] Could not read the installed model {pair}: {ex.Message}");
                return null;
            }
        }

        public static long GetInstalledSize(Pair pair)
        {
            string dir = GetPairDirectory(pair);
            return Directory.Exists(dir) ? new DirectoryInfo(dir).EnumerateFiles().Sum(f => f.Length) : 0;
        }

        public static void Delete(Pair pair)
        {
            string dir = GetPairDirectory(pair);
            if (Directory.Exists(dir))
                Directory.Delete(dir, recursive: true);
            Console.WriteLine($"[Firefox Translations] Deleted model {pair}");
        }

        /// <summary>Every installed pair, for the delete list in Settings.</summary>
        public static List<Pair> GetInstalledPairs()
        {
            var pairs = new List<Pair>();
            string root = GetModelRoot();
            if (!Directory.Exists(root))
                return pairs;
            foreach (string dir in Directory.EnumerateDirectories(root))
            {
                string[] parts = Path.GetFileName(dir).Split('-', 2);
                // zh-Hans-en splits as zh / Hans-en, so split on the side that is English
                string name = Path.GetFileName(dir);
                Pair? pair = name.StartsWith("en-", StringComparison.Ordinal) ? new Pair("en", name.Substring(3))
                    : name.EndsWith("-en", StringComparison.Ordinal) ? new Pair(name.Substring(0, name.Length - 3), "en")
                    : parts.Length == 2 ? new Pair(parts[0], parts[1]) : null;
                if (pair is Pair p && IsInstalled(p))
                    pairs.Add(p);
            }
            return pairs;
        }

        // ----- Catalog -----

        /// <summary>
        /// The models Firefox offers on desktop, newest release version per direction. Read once per
        /// run; when Mozilla's server cannot be reached the last catalog saved on disk is used.
        /// </summary>
        public static async Task<IReadOnlyDictionary<string, PairModel>> GetCatalogAsync(CancellationToken token = default)
        {
            if (_catalog != null)
                return _catalog;

            await _catalogLock.WaitAsync(token);
            try
            {
                if (_catalog != null)
                    return _catalog;

                string cachePath = Path.Combine(GetModelRoot(), CatalogCacheFileName);
                string json;
                try
                {
                    json = await _httpClient.GetStringAsync(RecordsUrl, token);
                    Directory.CreateDirectory(GetModelRoot());
                    await File.WriteAllTextAsync(cachePath, json, token);
                }
                catch (Exception ex) when (ex is not OperationCanceledException && File.Exists(cachePath))
                {
                    Console.WriteLine($"[Firefox Translations] Catalog download failed ({ex.Message}); using the saved copy");
                    json = await File.ReadAllTextAsync(cachePath, token);
                }

                _catalog = ParseCatalog(json);
                Console.WriteLine($"[Firefox Translations] Catalog: {_catalog.Count} language directions");
                return _catalog;
            }
            finally
            {
                _catalogLock.Release();
            }
        }

        private static Dictionary<string, PairModel> ParseCatalog(string json)
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            var records = new List<(string From, string To, string Version, ModelFile File)>();

            foreach (JsonElement record in doc.RootElement.GetProperty("data").EnumerateArray())
            {
                string filter = record.TryGetProperty("filter_expression", out JsonElement f) ? (f.GetString() ?? "").Trim() : "";
                if (filter.Length > 0 && filter != DesktopOrPrereleaseFilter)
                    continue;

                string version = record.GetProperty("version").GetString() ?? "";
                // Pre-release versions (1.0a1) are meant for Nightly
                if (ParseVersion(version) == null)
                    continue;

                if (!record.TryGetProperty("attachment", out JsonElement attachment))
                    continue;

                records.Add((
                    record.GetProperty("fromLang").GetString() ?? "",
                    record.GetProperty("toLang").GetString() ?? "",
                    version,
                    new ModelFile(
                        record.GetProperty("fileType").GetString() ?? "",
                        record.GetProperty("name").GetString() ?? "",
                        attachment.GetProperty("location").GetString() ?? "",
                        attachment.GetProperty("size").GetInt64(),
                        attachment.GetProperty("hash").GetString() ?? "")));
            }

            var catalog = new Dictionary<string, PairModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var direction in records.GroupBy(r => new Pair(r.From, r.To)))
            {
                // Newest version that has a complete set of files
                foreach (var version in direction.GroupBy(r => r.Version).OrderByDescending(g => ParseVersion(g.Key)))
                {
                    var files = version
                        .GroupBy(r => r.File.FileType)
                        .Select(g => g.First().File)
                        .ToList();
                    bool hasVocab = files.Any(x => x.FileType == "vocab") ||
                                    (files.Any(x => x.FileType == "srcvocab") && files.Any(x => x.FileType == "trgvocab"));
                    if (files.Any(x => x.FileType == "model") && files.Any(x => x.FileType == "lex") && hasVocab)
                    {
                        catalog[direction.Key.ToString()] = new PairModel(direction.Key.From, direction.Key.To, version.Key, files);
                        break;
                    }
                }
            }
            return catalog;
        }

        private static Version? ParseVersion(string version) =>
            System.Version.TryParse(version.Contains('.') ? version : version + ".0", out Version? v) ? v : null;

        // ----- Download -----

        /// <summary>
        /// Download the models of <paramref name="pairs"/> that are missing or outdated. Reports
        /// (message, percent). Throws when a pair is not offered or a download fails.
        /// </summary>
        public static async Task DownloadAsync(IReadOnlyList<Pair> pairs, IProgress<(string Message, int Percent)>? progress,
                                               CancellationToken token)
        {
            var catalog = await GetCatalogAsync(token);
            string baseUrl = await GetAttachmentsBaseUrlAsync(token);

            var models = new List<PairModel>();
            foreach (Pair pair in pairs)
            {
                if (!catalog.TryGetValue(pair.ToString(), out PairModel? model))
                    throw new InvalidOperationException($"No Firefox model for {pair}");
                if (ReadInstalledVersion(pair) == model.Version)
                    continue;
                models.Add(model);
            }

            long totalBytes = models.Sum(m => m.TotalSize);
            long doneBytes = 0;
            foreach (PairModel model in models)
            {
                var pair = new Pair(model.From, model.To);
                string dir = GetPairDirectory(pair);
                // Kept after a failed download, so the next attempt resumes the files already there
                string tempDir = dir + ".download";
                Directory.CreateDirectory(tempDir);

                foreach (ModelFile file in model.Files)
                {
                    string path = Path.Combine(tempDir, file.Name);
                    long fileStart = doneBytes;
                    await DownloadFileAsync(baseUrl + file.Location, path, file, written =>
                    {
                        long overall = fileStart + written;
                        int percent = totalBytes > 0 ? (int)(overall * 100 / totalBytes) : 100;
                        progress?.Report(($"{pair}: {file.Name} ({FormatSize(overall)} / {FormatSize(totalBytes)})", percent));
                    }, token);
                    doneBytes += file.Size;
                }

                WriteConfig(tempDir, model);
                WriteManifest(tempDir, model);

                // Replace the old version only once the new one is complete
                if (Directory.Exists(dir))
                    Directory.Delete(dir, recursive: true);
                Directory.Move(tempDir, dir);
                Console.WriteLine($"[Firefox Translations] Installed {pair} version {model.Version}");
            }

            progress?.Report(("", 100));
        }

        private static async Task<string> GetAttachmentsBaseUrlAsync(CancellationToken token)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(await _httpClient.GetStringAsync(ServerInfoUrl, token));
                string? url = doc.RootElement.GetProperty("capabilities").GetProperty("attachments").GetProperty("base_url").GetString();
                if (!string.IsNullOrEmpty(url))
                    return url.EndsWith('/') ? url : url + "/";
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Console.WriteLine($"[Firefox Translations] Could not read the attachments URL ({ex.Message}); using the default");
            }
            return DefaultAttachmentsBaseUrl;
        }

        private static async Task<bool> HasExpectedHashAsync(string path, ModelFile file, CancellationToken token)
        {
            await using var stream = File.OpenRead(path);
            string hash = Convert.ToHexString(await SHA256.HashDataAsync(stream, token));
            return hash.Equals(file.Hash, StringComparison.OrdinalIgnoreCase);
        }

        // Resumes a partly downloaded file (HTTP Range) and retries with growing pauses, so a
        // dropped connection or a short network outage does not restart a 60 MB file
        private static async Task DownloadFileAsync(string url, string path, ModelFile file, Action<long> onProgress, CancellationToken token)
        {
            const int maxAttempts = 5;
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    long existing = File.Exists(path) ? new FileInfo(path).Length : 0;
                    if (existing == file.Size && await HasExpectedHashAsync(path, file, token))
                    {
                        onProgress(file.Size);
                        return; // left complete by an earlier attempt
                    }
                    if (existing >= file.Size)
                    {
                        File.Delete(path);
                        existing = 0;
                    }

                    using var request = new HttpRequestMessage(HttpMethod.Get, url);
                    if (existing > 0)
                        request.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(existing, null);

                    using (var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token))
                    {
                        response.EnsureSuccessStatusCode();
                        // A server that ignores the range sends the whole file again
                        bool resumed = existing > 0 && response.StatusCode == System.Net.HttpStatusCode.PartialContent;
                        if (!resumed)
                            existing = 0;

                        await using var source = await response.Content.ReadAsStreamAsync(token);
                        await using var target = new FileStream(path, resumed ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None);
                        byte[] buffer = new byte[81920];
                        long written = existing, lastReport = 0;
                        int read;
                        while ((read = await source.ReadAsync(buffer, token)) > 0)
                        {
                            await target.WriteAsync(buffer.AsMemory(0, read), token);
                            written += read;
                            if (written - lastReport >= 512 * 1024)
                            {
                                lastReport = written;
                                onProgress(written);
                            }
                        }
                    }

                    // The catalog gives the SHA-256 of every file
                    if (!await HasExpectedHashAsync(path, file, token))
                    {
                        File.Delete(path); // start this file over on the next attempt
                        throw new InvalidDataException($"{file.Name}: checksum mismatch");
                    }
                    onProgress(file.Size);
                    return;
                }
                catch (Exception ex) when (ex is not OperationCanceledException && attempt < maxAttempts)
                {
                    Console.WriteLine($"[Firefox Translations] {file.Name} attempt {attempt} failed: {ex.Message}");
                    await Task.Delay(TimeSpan.FromSeconds(2 * attempt), token); // 2, 4, 6, 8 s
                }
            }
        }

        // Same settings Firefox uses for these models (greedy decoding, int8 GEMM)
        private static void WriteConfig(string dir, PairModel model)
        {
            string Name(string type) => model.Files.First(f => f.FileType == type).Name;
            bool sharedVocab = model.Files.Any(f => f.FileType == "vocab");
            string modelName = Name("model");

            var sb = new StringBuilder();
            sb.AppendLine("relative-paths: true");
            sb.AppendLine("models:");
            sb.AppendLine($"- {modelName}");
            sb.AppendLine("vocabs:");
            sb.AppendLine($"- {(sharedVocab ? Name("vocab") : Name("srcvocab"))}");
            sb.AppendLine($"- {(sharedVocab ? Name("vocab") : Name("trgvocab"))}");
            sb.AppendLine("shortlist:");
            sb.AppendLine($"- {Name("lex")}");
            sb.AppendLine("- false");
            sb.AppendLine("beam-size: 1");
            sb.AppendLine("normalize: 1.0");
            sb.AppendLine("word-penalty: 0");
            sb.AppendLine("max-length-break: 128");
            sb.AppendLine("mini-batch-words: 1024");
            sb.AppendLine("workspace: 128");
            sb.AppendLine("max-length-factor: 2.0");
            sb.AppendLine("skip-cost: true");
            sb.AppendLine("cpu-threads: 0");
            sb.AppendLine("quiet: true");
            sb.AppendLine("quiet-translation: true");
            sb.AppendLine($"gemm-precision: {(modelName.Contains("alphas") ? "int8shiftAlphaAll" : "int8shiftAll")}");
            File.WriteAllText(Path.Combine(dir, ConfigFileName), sb.ToString());
        }

        private static void WriteManifest(string dir, PairModel model)
        {
            var manifest = new
            {
                from = model.From,
                to = model.To,
                version = model.Version,
                files = model.Files.Select(f => new { name = f.Name, size = f.Size, hash = f.Hash }),
            };
            File.WriteAllText(Path.Combine(dir, ManifestFileName),
                JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
        }

        public static string FormatSize(long bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / (1024.0 * 1024):F1} MB" : $"{bytes / 1024.0:F0} KB";
    }
}
