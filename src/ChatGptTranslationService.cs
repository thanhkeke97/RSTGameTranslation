using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace RSTGameTranslation
{
    public class ChatGptTranslationService : ITranslationService
    {
        private static readonly HttpClient _httpClient = CreateHttpClient();

        /// <summary>Open the HTTPS connection before the first translation (see TranslationWarmUp).</summary>
        internal static Task WarmUpConnectionAsync() =>
            TranslationWarmUp.OpenConnectionsAsync(_httpClient, "ChatGPT", "https://api.openai.com/");

        // reasoning_effort values tried in order, fastest first; supported values differ per model
        // GPT-6 models accept none/low/medium/high/xhigh/max (no "minimal"); if a value is
        // rejected the step-down ladder below falls back to lower efforts.
        private static readonly string[] ReasoningEfforts = { "none", "low", "medium" };

        // Parameters this service sends that a model may not support
        private static readonly HashSet<string> OptionalParameters = new() { "temperature", "max_completion_tokens", "reasoning_effort", "response_format" };

        // Read OpenAI's 400 error ({"error": {"param": ..., "code": ...}}). If it names one of our optional
        // parameters, remember the adjustment for this model and return true so the request is retried.
        // Only parameters that were actually sent are adjusted, so every retry sends strictly less.
        private static bool TryAdjustRejectedParameter(string responseContent, string modelKey, int effortStep, ICollection<string> sentParameters)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(responseContent);
                if (!doc.RootElement.TryGetProperty("error", out JsonElement error))
                    return false;

                string param = error.TryGetProperty("param", out JsonElement paramElement) && paramElement.ValueKind == JsonValueKind.String
                    ? paramElement.GetString() ?? ""
                    : "";
                string code = error.TryGetProperty("code", out JsonElement codeElement) && codeElement.ValueKind == JsonValueKind.String
                    ? codeElement.GetString() ?? ""
                    : "";

                // A model that doesn't support response_format rejects it with a json_object error;
                // the param may be absent or named differently, so match on the code too.
                bool isResponseFormatError = param == "response_format" ||
                    code.Contains("json_object", StringComparison.OrdinalIgnoreCase);
                if (isResponseFormatError && sentParameters.Contains("response_format"))
                {
                    ReasoningFallback.Drop(modelKey, "response_format");
                    return true;
                }

                if (!OptionalParameters.Contains(param) || !sentParameters.Contains(param))
                    return false;

                if (param == "reasoning_effort")
                {
                    // A value this model doesn't support: try the next one; otherwise the model has no reasoning control
                    if (code == "unsupported_value" && effortStep + 1 < ReasoningEfforts.Length)
                    {
                        ReasoningFallback.StepDown(modelKey, effortStep, $"reasoning_effort={ReasoningEfforts[effortStep]}");
                        return true;
                    }
                }

                ReasoningFallback.Drop(modelKey, param);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        // Default headers are set once here: the client is static but a new service is created per translation,
        // so adding them in the constructor would append another User-Agent value on every call
        private static HttpClient CreateHttpClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };
            client.DefaultRequestHeaders.Add("User-Agent", "WPFScreenCapture");
            return client;
        }

        // The shared chatgpt_config.txt is created by ConfigManager.EnsureServiceConfigFilesExist()

        public Task<string?> TranslateAsync(string jsonData, string prompt) =>
            TranslateAsync(jsonData, prompt, ConfigManager.Instance.GetChatGptApiKey(), new HashSet<string>());

        // triedKeys: keys this request already failed with, so a key switch never retries one
        private async Task<string?> TranslateAsync(string jsonData, string prompt, string apiKey, HashSet<string> triedKeys)
        {
            try
            {
                // Get API key and model from config
                string model = ConfigManager.Instance.GetChatGptModel();

                // Validate we have an API key
                if (string.IsNullOrWhiteSpace(apiKey))
                {
                    Console.WriteLine("ChatGPT API key is missing. Please set it in the settings.");
                    return null;
                }

                // Log the original input
                //Console.WriteLine($"ChatGPT input JSON: {jsonData}");

                // Build messages array for ChatGPT API. Same shape as the other LLM services:
                // the caller-supplied prompt (with language placeholders already resolved) plus the data.
                var messages = new List<Dictionary<string, string>>();

                string userContent = string.IsNullOrWhiteSpace(prompt)
                    ? jsonData
                    : prompt + "\n" + jsonData;

                messages.Add(new Dictionary<string, string>
                {
                    { "role", "user" },
                    { "content", userContent }
                });

                // Create request body. Optional parameters that a model rejected earlier are left out
                // (reasoning models refuse a custom temperature, older ones don't know reasoning_effort).
                string modelKey = "ChatGPT:" + model;
                var requestBody = new Dictionary<string, object>
                {
                    { "model", model },
                    { "messages", messages },
                };
                if (!ReasoningFallback.IsDropped(modelKey, "temperature"))
                {
                    requestBody["temperature"] = 0.3; // Lower temperature for more consistent translations
                }
                if (!ReasoningFallback.IsDropped(modelKey, "max_completion_tokens"))
                {
                    // Replaces the deprecated max_tokens; on reasoning models it also covers reasoning tokens
                    requestBody["max_completion_tokens"] = 4096;
                }
                if (!ReasoningFallback.IsDropped(modelKey, "response_format"))
                {
                    // Ask for strict JSON output; dropped after a model rejects it
                    requestBody["response_format"] = new Dictionary<string, string> { { "type", "json_object" } };
                }

                // Prefer speed: as little reasoning as the model allows
                int effortStep = ReasoningFallback.GetStep(modelKey);
                string? reasoningEffort = ConfigManager.Instance.IsLlmPreferSpeedEnabled() &&
                                          !ReasoningFallback.IsDropped(modelKey, "reasoning_effort") &&
                                          effortStep < ReasoningEfforts.Length
                    ? ReasoningEfforts[effortStep]
                    : null;
                if (reasoningEffort != null)
                {
                    requestBody["reasoning_effort"] = reasoningEffort;
                }

                // Serialize the request body
                string requestJson = JsonSerializer.Serialize(requestBody);

                // Set up HTTP request
                var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/chat/completions");
                request.Headers.Add("Authorization", $"Bearer {apiKey}");
                request.Content = new StringContent(requestJson, Encoding.UTF8, "application/json");

                // Send request to OpenAI API
                var response = await _httpClient.SendAsync(request);
                string responseContent = await response.Content.ReadAsStringAsync();

                // Check if request was successful
                if (response.IsSuccessStatusCode)
                {
                    // Log raw response before any processing
                    LogManager.Instance.LogLlmReply(responseContent);

                    // Log to console for debugging (limited to first 500 chars)
                    if (responseContent.Length > 500)
                    {
                        Console.WriteLine($"ChatGPT API response: {responseContent.Substring(0, 500)}...");
                    }
                    else
                    {
                        Console.WriteLine($"ChatGPT API response: {responseContent}");
                    }

                    try
                    {
                        // Parse response
                        var responseObj = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(responseContent);
                        if (responseObj != null && responseObj.TryGetValue("choices", out JsonElement choices) && choices.GetArrayLength() > 0)
                        {
                            var firstChoice = choices[0];
                            string translatedText = firstChoice.GetProperty("message").GetProperty("content").GetString() ?? "";

                            // Log the extracted translation
                            if (translatedText.Length > 100)
                            {
                                Console.WriteLine($"ChatGPT translation extracted: {translatedText.Substring(0, 100)}...");
                            }
                            else
                            {
                                Console.WriteLine($"ChatGPT translation extracted: {translatedText}");
                            }

                            // Clean up the response - sometimes there might be markdown code block markers
                            translatedText = translatedText.Trim();
                            if (translatedText.StartsWith("```json"))
                            {
                                translatedText = translatedText.Substring(7);
                            }
                            else if (translatedText.StartsWith("```"))
                            {
                                translatedText = translatedText.Substring(3);
                            }

                            if (translatedText.EndsWith("```"))
                            {
                                translatedText = translatedText.Substring(0, translatedText.Length - 3);
                            }
                            translatedText = translatedText.Trim();

                            // Clean up escape sequences and newlines in the JSON
                            if (translatedText.StartsWith("{") && translatedText.EndsWith("}"))
                            {
                                // Properly escape newlines within JSON strings - don't convert to literal newlines
                                // as it will break JSON parsing

                                // Make sure it doesn't have additional newlines that could cause issues

                                if (translatedText.Contains("\r\n"))
                                {
                                    // We'll replace literal Windows newlines with spaces to avoid formatting issues
                                    translatedText = translatedText.Replace("\r\n", " ");
                                }


                                // Replace nicely formatted JSON (with newlines) with compact JSON for better parsing
                                try
                                {
                                    var tempJson = JsonSerializer.Deserialize<object>(translatedText);
                                    var options = new JsonSerializerOptions
                                    {
                                        WriteIndented = false // This ensures compact JSON without any newlines
                                    };
                                    translatedText = JsonSerializer.Serialize(tempJson, options);
                                    Console.WriteLine("Successfully normalized JSON format");
                                }
                                catch (Exception ex)
                                {
                                    Console.WriteLine($"Failed to normalize JSON format: {ex.Message}");
                                }
                            }

                            // Return the model's content as-is (JSON or plain text), same as the other
                            // OpenAI-compatible services. Logic.ExtractInnerContentFromResponse parses it.
                            return translatedText;
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"Error processing ChatGPT response: {ex.Message}");
                        return null;
                    }
                }
                else
                {
                    Console.WriteLine($"Error calling ChatGPT API: {response.StatusCode}");
                    Console.WriteLine($"Response: {responseContent}");

                    // A model-specific parameter was rejected: adjust it and try again
                    if (response.StatusCode == HttpStatusCode.BadRequest &&
                        TryAdjustRejectedParameter(responseContent, modelKey, effortStep, requestBody.Keys))
                    {
                        return await TranslateAsync(jsonData, prompt, apiKey, triedKeys);
                    }

                    // Rate limit, quota or invalid key: retry with another key
                    if (ApiKeyRotation.ShouldSwitchApiKey(response.StatusCode, responseContent) &&
                        ApiKeyRotation.GetKeyToRetry("ChatGPT", apiKey, triedKeys) is string nextKey)
                    {
                        return await TranslateAsync(jsonData, prompt, nextKey, triedKeys);
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error in ChatGptTranslationService.TranslateAsync: {ex.Message}");
                return null;
            }
        }
    }
}