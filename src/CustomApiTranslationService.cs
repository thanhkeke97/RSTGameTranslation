using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace RSTGameTranslation
{
    public class CustomApiTranslationService : ITranslationService
    {
        private static readonly HttpClient _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
        private static int _consecutiveFailures = 0;
        private int delayMS = 100;

        private const string ChatCompletionsPath = "/chat/completions";

        // The path of an API base URL: ends with a version (/v1, /v1beta, /api/v3, /compatible-mode/v1)
        // or with /openai (Gemini's .../v1beta/openai)
        private static readonly Regex BaseUrlPath = new Regex(@"/(v\d+[a-z0-9]*|openai)$", RegexOptions.IgnoreCase);

        /// <summary>
        /// The URL requests are sent to. Users often enter the API base URL the way OpenAI SDKs take it
        /// (https://api.deepseek.com, https://api.openai.com/v1); /chat/completions is added to those.
        /// Any other URL is used as entered, so full endpoints and proxies with their own path keep working.
        /// </summary>
        public static string ResolveEndpoint(string url)
        {
            url = url.Trim();
            // "api.deepseek.com" without a scheme
            if (url.Length > 0 && !url.Contains("://"))
                url = "https://" + url;
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return url;

            string path = uri.AbsolutePath.TrimEnd('/');
            if (path.EndsWith(ChatCompletionsPath, StringComparison.OrdinalIgnoreCase))
                return url;
            if (path.Length > 0 && !BaseUrlPath.IsMatch(path))
                return url;

            return new UriBuilder(uri) { Path = path + ChatCompletionsPath }.Uri.AbsoluteUri;
        }

        /// <summary>
        /// Translate text using the Custom API
        /// </summary>
        /// <param name="jsonData">The JSON data to translate</param>
        /// <param name="prompt">The prompt to guide the translation</param>
        /// <returns>The translation result as a JSON string or null if translation failed</returns>
        public Task<string?> TranslateAsync(string jsonData, string prompt) =>
            TranslateAsync(jsonData, prompt, ConfigManager.Instance.GetCustomApiKey().Trim(), new HashSet<string>());

        // triedKeys: keys this request already failed with, so a key switch never retries one
        private async Task<string?> TranslateAsync(string jsonData, string prompt, string apiKey, HashSet<string> triedKeys)
        {
            try
            {
                if (string.IsNullOrEmpty(apiKey))
                {
                    Console.WriteLine("Custom API key not configured");
                    return null;
                }
                // Get model from config
                string model = ConfigManager.Instance.GetCustomApiModel();

                var requestContent = new Dictionary<string, object>
                {
                    ["model"] = model,
                    ["messages"] = new[]
                    {
                        new
                        {
                            role = "user",
                            content = $"{prompt}\n{jsonData}"
                        }
                    }
                };

                // Null means server default: omit the field so existing endpoints keep their behavior.
                // Explicit true/false values are sent so users can enable or disable thinking.
                bool? thinking = ConfigManager.Instance.GetCustomApiThinking();
                if (thinking.HasValue)
                {
                    requestContent["chat_template_kwargs"] = new Dictionary<string, object>
                    {
                        ["enable_thinking"] = thinking.Value
                    };
                }

                var jsonOptions = new JsonSerializerOptions
                {
                    Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
                };
                string requestJson = JsonSerializer.Serialize(requestContent, jsonOptions);
                var content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                string url = ResolveEndpoint(ConfigManager.Instance.GetCustomApiUrl());
                // The key goes on this request only: the HttpClient is shared by concurrent requests
                using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
                request.Headers.Add("Authorization", $"Bearer {apiKey}");
                HttpResponseMessage response = await _httpClient.SendAsync(request);

                if (response.IsSuccessStatusCode)
                {
                    string jsonResponse = await response.Content.ReadAsStringAsync();
                    // Reset consecutive failures counter on success
                    _consecutiveFailures = 0;
                    TranslationErrorNotifier.Reset("Custom API");

                    // Log the raw Custom API response before returning it
                    LogManager.Instance.LogLlmReply(jsonResponse);

                    return jsonResponse;
                }
                else
                {
                    string errorMessage = await response.Content.ReadAsStringAsync();
                    _consecutiveFailures++;
                    Console.WriteLine($"Custom API error: {response.StatusCode}, {errorMessage}, error count: {_consecutiveFailures}");

                    // Wrong URL: retrying will not fix it, so say so right away and show where the request went
                    if (response.StatusCode == HttpStatusCode.NotFound || response.StatusCode == HttpStatusCode.MethodNotAllowed)
                    {
                        System.IO.File.WriteAllText("custom_api_last_error.txt", $"Custom API error: {response.StatusCode}\nURL: {url}\n\nFull response: {errorMessage}");
                        TranslationErrorNotifier.ShowOnce("Custom API",
                            string.Format(LocalizationManager.Instance.Strings["Msg_CustomApiUrlNotFound"], (int)response.StatusCode, url),
                            LocalizationManager.Instance.Strings["Title_CustomApiError"]);
                        await Task.Delay(delayMS);
                        return null;
                    }

                    // Rate limit, quota or invalid key: retry with another key
                    if (ApiKeyRotation.ShouldSwitchApiKey(response.StatusCode, errorMessage) &&
                        ApiKeyRotation.GetKeyToRetry("Custom API", apiKey, triedKeys) is string nextKey)
                    {
                        return await TranslateAsync(jsonData, prompt, nextKey, triedKeys);
                    }
                    try
                    {
                        using JsonDocument errorDoc = JsonDocument.Parse(errorMessage);
                        if (errorDoc.RootElement.TryGetProperty("error", out JsonElement errorElement))
                        {
                            string detailedError = "";

                            // Extract error message
                            if (errorElement.TryGetProperty("message", out JsonElement messageElement))
                            {
                                detailedError = messageElement.GetString() ?? "";
                            }
                            // ignore error if it's a rate limit error
                            if (_consecutiveFailures > 3)
                            {
                                // Write error to file
                                System.IO.File.WriteAllText("custom_api_last_error.txt", $"Custom API error: {detailedError}\n\nResponse code: {response.StatusCode}\nFull response: {errorMessage}");

                                // Show error message to user
                                TranslationErrorNotifier.ShowOnce("Custom API",
                                    string.Format(LocalizationManager.Instance.Strings["Msg_CustomApiError"], detailedError),
                                    LocalizationManager.Instance.Strings["Title_CustomApiError"]);
                            }
                            await Task.Delay(delayMS);
                            return null;
                        }
                    }
                    catch (JsonException)
                    {
                        // If we can't parse as JSON, just use the raw message
                    }
                    if (_consecutiveFailures > 3)
                    {
                        // Write error to file
                        System.IO.File.WriteAllText("custom_api_last_error.txt", $"Custom API error: {response.StatusCode}\n\nFull response: {errorMessage}");

                        // Show general error if JSON parsing failed
                        TranslationErrorNotifier.ShowOnce("Custom API",
                            string.Format(LocalizationManager.Instance.Strings["Msg_CustomApiErrorStatus"], response.StatusCode, errorMessage),
                            LocalizationManager.Instance.Strings["Title_CustomApiError"]);
                    }
                    await Task.Delay(delayMS);
                    return null;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Translation API error: {ex.Message}");

                // Write error to file
                System.IO.File.WriteAllText("custom_api_last_error.txt", $"Custom API error: {ex.Message}\n\nStack trace: {ex.StackTrace}");

                // Show error message to user
                TranslationErrorNotifier.ShowOnce("Custom API",
                    string.Format(LocalizationManager.Instance.Strings["Msg_CustomApiException"], ex.Message),
                    LocalizationManager.Instance.Strings["Title_CustomApiError"]);

                return null;
            }
        }
    }
}