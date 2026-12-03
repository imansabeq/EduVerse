using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace EduVerse.Api.Services;

/// <summary>Thrown when no Gemini API key is configured. Controllers turn it into HTTP 503.</summary>
public class AiNotConfiguredException : Exception
{
    public AiNotConfiguredException(string message) : base(message) { }
}

/// <summary>Thrown when Google's API fails or answers something unexpected. Controllers turn it into HTTP 502.</summary>
public class AiUpstreamException : Exception
{
    public AiUpstreamException(string message) : base(message) { }
}

/// <summary>
/// Talks to Google Gemini with plain HTTP (no SDK).
/// Settings: Gemini:ApiKey, Gemini:Model. The key is never written in code.
/// </summary>
public class GeminiService
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;

    public GeminiService(HttpClient http, IConfiguration config)
    {
        _http = http;
        _config = config;
    }

    private string? ApiKey
    {
        get
        {
            var key = _config["Gemini:ApiKey"];
            if (string.IsNullOrWhiteSpace(key)) return null;
            if (key.StartsWith("PASTE_", StringComparison.OrdinalIgnoreCase)) return null;
            return key.Trim();
        }
    }

    public bool IsConfigured => ApiKey != null;

    /// <summary>
    /// Sends parts (text or inlineData objects) to Gemini and returns the text of the answer.
    /// When asJson is true, Gemini is asked to reply with JSON only.
    /// </summary>
    public async Task<string> GenerateAsync(List<object> parts, bool asJson, CancellationToken ct = default)
    {
        var key = ApiKey;
        if (key == null)
        {
            throw new AiNotConfiguredException(
                "AI features are turned off because no Gemini API key is configured. " +
                "Set Gemini:ApiKey in appsettings.json (or the environment variable Gemini__ApiKey) and restart.");
        }

        var model = _config["Gemini:Model"];
        if (string.IsNullOrWhiteSpace(model)) model = "gemini-2.5-flash";
        var url = "https://generativelanguage.googleapis.com/v1beta/models/" + model + ":generateContent";

        var body = new Dictionary<string, object>
        {
            ["contents"] = new object[] { new { role = "user", parts = parts } }
        };
        if (asJson)
        {
            body["generationConfig"] = new { responseMimeType = "application/json", temperature = 0.4 };
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        request.Headers.Add("x-goog-api-key", key);
        request.Content = new StringContent(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
        {
            throw new AiUpstreamException("Could not reach the Gemini service: " + ex.Message);
        }

        var text = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiUpstreamException($"Gemini returned HTTP {(int)response.StatusCode}. Check the API key and model name. Details: {Shorten(text)}");
        }

        try
        {
            using var doc = JsonDocument.Parse(text);
            var sb = new StringBuilder();
            var contentParts = doc.RootElement.GetProperty("candidates")[0].GetProperty("content").GetProperty("parts");
            foreach (var p in contentParts.EnumerateArray())
            {
                if (p.TryGetProperty("text", out var t)) sb.Append(t.GetString());
            }
            var result = sb.ToString();
            if (string.IsNullOrWhiteSpace(result)) throw new AiUpstreamException("Gemini returned an empty answer.");
            return result;
        }
        catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is ArgumentOutOfRangeException)
        {
            throw new AiUpstreamException("Gemini sent a response in an unexpected shape (it may have blocked the request). " + Shorten(text));
        }
    }

    private static string Shorten(string s) => s.Length <= 400 ? s : s.Substring(0, 400) + "...";
}
