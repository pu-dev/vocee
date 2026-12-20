import Foundation
import VoceeCore

/// Language of the app's own text, picked in Settings. `system` follows macOS.
enum AppLanguage: String, CaseIterable {
  case system
  case english = "en"
  case polish = "pl"

  /// Each language in its own language, so it can be found from either UI.
  var displayName: String {
    switch self {
    case .system: return L("System default")
    case .english: return "English"
    case .polish: return "Polski"
    }
  }

  /// The .lproj folder to read text from. Falls back to the main bundle, which
  /// follows the macOS language (and has no .lproj at all under `swift run`).
  var bundle: Bundle {
    guard self != .system,
      let path = Bundle.main.path(forResource: rawValue, ofType: "lproj"),
      let bundle = Bundle(path: path)
    else { return .main }
    return bundle
  }
}

/// UI text in the language chosen in Settings. Keys are the English text, as in
/// Localizable.strings; interpolations become %@ / %lld there.
func L(_ value: String.LocalizationValue) -> String {
  String(localized: value, bundle: localizationBundle)
}

extension WhisperLanguage {
  /// The language's name in the app's UI language. The English `displayName` is the
  /// key in Localizable.strings; the CLI keeps using `displayName` as is.
  var localizedName: String {
    localizationBundle.localizedString(forKey: displayName, value: nil, table: nil)
  }
}
