import Foundation

/// Default address of the local MLX whisper server (`dev/run-local`).
public let defaultSttBaseUrl = "http://127.0.0.1:9991"

/// Whisper model size to request from the MLX whisper server. Repo IDs match
/// `mlx-whisper/dev/download-model`.
public enum WhisperModel: String, CaseIterable, Sendable {
  case medium
  case turbo
  case large

  public var displayName: String {
    switch self {
    case .medium: return "Medium"
    case .turbo: return "Turbo"
    case .large: return "Large"
    }
  }

  public var repoId: String {
    switch self {
    case .medium: return "mlx-community/whisper-medium"
    case .turbo: return "mlx-community/whisper-large-v3-turbo"
    case .large: return "mlx-community/whisper-large-v3-mlx"
    }
  }
}

/// Language of the speech, sent to the whisper server as an ISO-639-1 code,
/// or "auto" to let whisper detect it. The server assumes English when none
/// is sent.
public enum WhisperLanguage: String, CaseIterable, Sendable {
  case auto = "auto"
  case english = "en"
  case polish = "pl"
  case bulgarian = "bg"
  case romanian = "ro"
  case german = "de"
  case czech = "cs"
  case slovak = "sk"
  case french = "fr"
  case spanish = "es"

  public var code: String { rawValue }

  public var displayName: String {
    switch self {
    case .auto: return "Auto-detect"
    case .english: return "English"
    case .polish: return "Polish"
    case .bulgarian: return "Bulgarian"
    case .romanian: return "Romanian"
    case .german: return "German"
    case .czech: return "Czech"
    case .slovak: return "Slovak"
    case .french: return "French"
    case .spanish: return "Spanish"
    }
  }
}

public enum SttError: Error, LocalizedError {
  case badResponse(Int, String)
  case missingText

  public var errorDescription: String? {
    switch self {
    case .badResponse(let status, let body):
      return "Speech-to-text request failed (\(status)): \(body)"
    case .missingText:
      return "Speech-to-text response missing 'text' field"
    }
  }
}

public struct SttClient {
  public var baseUrl: String
  public var model: String
  public var apiKey: String?
  /// ISO-639-1 code of the spoken language, e.g. "en" or "pl", or "auto".
  public var language: String

  public init(baseUrl: String, model: String, apiKey: String?, language: String = WhisperLanguage.english.code) {
    self.baseUrl = baseUrl
    self.model = model
    self.apiKey = apiKey
    self.language = language
  }

  /// Builds a client from the `STT_BASE_URL` / `STT_MODEL` / `STT_API_KEY` /
  /// `STT_LANGUAGE` environment variables, falling back to `baseUrl` /
  /// `whisperModel` / `language`.
  public static func fromEnvironment(
    baseUrl: String = defaultSttBaseUrl,
    whisperModel: WhisperModel = .large,
    language: WhisperLanguage = .english
  ) -> SttClient {
    let env = ProcessInfo.processInfo.environment
    return SttClient(
      baseUrl: env["STT_BASE_URL"] ?? baseUrl,
      model: env["STT_MODEL"] ?? whisperModel.repoId,
      apiKey: env["STT_API_KEY"],
      language: env["STT_LANGUAGE"] ?? language.code
    )
  }

  public func transcribe(wav: Data, filename: String = "recording.wav") async throws -> String {
    let boundary = "Boundary-\(UUID().uuidString)"
    var body = Data()

    func appendField(_ name: String, _ value: String) {
      body.append("--\(boundary)\r\n".data(using: .utf8)!)
      body.append("Content-Disposition: form-data; name=\"\(name)\"\r\n\r\n".data(using: .utf8)!)
      body.append("\(value)\r\n".data(using: .utf8)!)
    }

    body.append("--\(boundary)\r\n".data(using: .utf8)!)
    body.append(
      "Content-Disposition: form-data; name=\"file\"; filename=\"\(filename)\"\r\n"
        .data(using: .utf8)!)
    body.append("Content-Type: audio/wav\r\n\r\n".data(using: .utf8)!)
    body.append(wav)
    body.append("\r\n".data(using: .utf8)!)

    appendField("model", model)
    appendField("language", language)
    body.append("--\(boundary)--\r\n".data(using: .utf8)!)

    let trimmedBase = baseUrl.hasSuffix("/") ? String(baseUrl.dropLast()) : baseUrl
    let url = URL(string: "\(trimmedBase)/api/stt")!

    var request = URLRequest(url: url)
    request.httpMethod = "POST"
    request.setValue("multipart/form-data; boundary=\(boundary)", forHTTPHeaderField: "Content-Type")
    if let apiKey, !apiKey.isEmpty {
      request.setValue("Bearer \(apiKey)", forHTTPHeaderField: "Authorization")
    }
    request.httpBody = body

    let (data, response) = try await URLSession.shared.data(for: request)
    guard let http = response as? HTTPURLResponse else {
      throw SttError.badResponse(-1, "no HTTP response")
    }
    guard (200..<300).contains(http.statusCode) else {
      throw SttError.badResponse(http.statusCode, String(data: data, encoding: .utf8) ?? "")
    }

    struct TranscriptionResponse: Decodable { let text: String? }
    let decoded = try JSONDecoder().decode(TranscriptionResponse.self, from: data)
    guard let text = decoded.text else { throw SttError.missingText }
    return text
  }
}
