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

sealed class SttException(string message) : Exception(message);

/// <summary>Client for the whisper server's POST /api/stt (mlx-whisper/src/server.py).</summary>
sealed class SttClient(string baseUrl, string model, string? apiKey)
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(5) };

    public string BaseUrl { get; } = baseUrl.TrimEnd('/');

    /// <summary>
    /// STT_BASE_URL / STT_MODEL / STT_API_KEY environment variables win over
    /// the settings, same as the Mac app.
    /// </summary>
    public static SttClient FromEnvironment(string baseUrl, WhisperModel model) => new(
        Environment.GetEnvironmentVariable("STT_BASE_URL") ?? baseUrl,
        Environment.GetEnvironmentVariable("STT_MODEL") ?? model.RepoId(),
        Environment.GetEnvironmentVariable("STT_API_KEY"));

    public async Task<string> TranscribeAsync(byte[] wav, CancellationToken ct = default)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(wav);
        file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
        form.Add(file, "file", "recording.wav");
        form.Add(new StringContent(model), "model");

        using var request = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/api/stt") { Content = form };
        if (!string.IsNullOrEmpty(apiKey))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var response = await Http.SendAsync(request, ct);
        var body = await response.Content.ReadAsStringAsync(ct);
        if (!response.IsSuccessStatusCode)
            throw new SttException($"Speech-to-text request failed ({(int)response.StatusCode}): {body}");

        using var json = JsonDocument.Parse(body);
        if (json.RootElement.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String)
            return text.GetString()!;
        throw new SttException("Speech-to-text response missing 'text' field");
    }

    /// <summary>Calls GET /ping; throws if the server can't be reached.</summary>
    public static async Task PingAsync(string baseUrl)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        using var response = await Http.GetAsync($"{baseUrl.TrimEnd('/')}/ping", cts.Token);
        response.EnsureSuccessStatusCode();
    }
}
