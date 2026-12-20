using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Vocee;

/// <summary>Whisper model to request. Repo IDs match the Mac app and mlx-whisper/dev/download-model.</summary>
enum WhisperModel
{
    Medium,
    Turbo,
    Large,
}

static class WhisperModelExtensions
{
    public static string RepoId(this WhisperModel model) => model switch
    {
        WhisperModel.Medium => "mlx-community/whisper-medium",
        WhisperModel.Turbo => "mlx-community/whisper-large-v3-turbo",
        WhisperModel.Large => "mlx-community/whisper-large-v3-mlx",
        _ => throw new ArgumentOutOfRangeException(nameof(model)),
    };
}

/// <summary>
/// Language of the speech, sent to the whisper server. Auto lets whisper
/// detect it. The server auto-detects when none is sent.
/// </summary>
enum WhisperLanguage
{
    Auto,
    English,
    Polish,
    Bulgarian,
    Romanian,
    German,
    Czech,
    Slovak,
    French,
    Spanish,
}

static class WhisperLanguageExtensions
{
    /// <summary>ISO-639-1 code, as whisper expects, or "auto".</summary>
    public static string Code(this WhisperLanguage language) => language switch
    {
        WhisperLanguage.Auto => "auto",
        WhisperLanguage.English => "en",
        WhisperLanguage.Polish => "pl",
        WhisperLanguage.Bulgarian => "bg",
        WhisperLanguage.Romanian => "ro",
        WhisperLanguage.German => "de",
        WhisperLanguage.Czech => "cs",
        WhisperLanguage.Slovak => "sk",
        WhisperLanguage.French => "fr",
        WhisperLanguage.Spanish => "es",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };
}

sealed class SttException(string message) : Exception(message);

/// <summary>Client for the whisper server's POST /api/stt (mlx-whisper/src/server.py).</summary>
sealed class SttClient(string baseUrl, string model, string? apiKey, string language)
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    /// <summary>How often a request the server turned away as busy (503) is sent again.</summary>
    const int BusyRetries = 3;

    /// <summary>Longest wait between busy retries, whatever Retry-After asks for.</summary>
    static readonly TimeSpan MaxBusyWait = TimeSpan.FromSeconds(10);

    public string BaseUrl { get; } = baseUrl.TrimEnd('/');

    /// <summary>
    /// STT_BASE_URL / STT_MODEL / STT_API_KEY / STT_LANGUAGE environment
    /// variables win over the settings, same as the Mac app.
    /// </summary>
    public static SttClient FromEnvironment(string baseUrl, WhisperModel model, WhisperLanguage language) => new(
        Environment.GetEnvironmentVariable("STT_BASE_URL") ?? baseUrl,
        Environment.GetEnvironmentVariable("STT_MODEL") ?? model.RepoId(),
        Environment.GetEnvironmentVariable("STT_API_KEY"),
        Environment.GetEnvironmentVariable("STT_LANGUAGE") ?? language.Code());

    public async Task<string> TranscribeAsync(byte[] wav, CancellationToken ct = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var response = await SendAsync(wav, ct);
            var body = await response.Content.ReadAsStringAsync(ct);

            // 503 means the server's queue is full: wait as Retry-After says and resend.
            if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
            {
                if (attempt >= BusyRetries)
                    throw new SttException(Strings.SttServerBusy);
                var wait = response.Headers.RetryAfter?.Delta ?? TimeSpan.FromSeconds(5);
                await Task.Delay(wait < MaxBusyWait ? wait : MaxBusyWait, ct);
                continue;
            }

            if (!response.IsSuccessStatusCode)
                throw new SttException(Strings.SttRequestFailed((int)response.StatusCode, body));

            using var json = JsonDocument.Parse(body);
            if (json.RootElement.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
                return text.GetString()!;
            throw new SttException(Strings.SttMissingText);
        }
    }

    /// <summary>Sends one POST /api/stt. A request can only be sent once, so each retry builds a new one.</summary>
    async Task<HttpResponseMessage> SendAsync(byte[] wav, CancellationToken ct)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(wav);
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "recording.wav");
        form.Add(new StringContent(model), "model");
        form.Add(new StringContent(language), "language");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/stt") { Content = form };
        if (!string.IsNullOrEmpty(apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        // The response body is already read in, so it outlives the request.
        return await Http.SendAsync(request, ct);
    }

    /// <summary>Calls GET /ping; throws if the server can't be reached.</summary>
    public static async Task PingAsync(string baseUrl)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        using var response = await Http.GetAsync($"{baseUrl.TrimEnd('/')}/ping", cts.Token);
        response.EnsureSuccessStatusCode();
    }
}
