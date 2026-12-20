import AppKit
import SwiftUI
import VoceeCore

struct SettingsView: View {
  @ObservedObject var settings: Settings

  var body: some View {
    VStack(alignment: .leading, spacing: 16) {
      Text(L("Settings"))
        .font(.headline)

      VStack(alignment: .leading, spacing: 4) {
        Text(L("Waveform bar size"))
        HStack {
          Slider(value: $settings.barScale, in: 0.5...2.0, step: 0.1)
          Text(verbatim: settings.barScale.formatted(.number.precision(.fractionLength(1))) + "×")
            .monospacedDigit()
            .frame(width: 40, alignment: .trailing)
        }
      }

      Toggle(L("Paste into active app when done"), isOn: $settings.pasteOnFinish)

      VStack(alignment: .leading, spacing: 4) {
        Text(L("MLX whisper server"))
        TextField("http://127.0.0.1:9991", text: $settings.sttBaseUrl)
          .textFieldStyle(.roundedBorder)
      }

      VStack(alignment: .leading, spacing: 4) {
        Text(L("Vocee model"))
        Picker("", selection: $settings.whisperModel) {
          ForEach(WhisperModel.allCases, id: \.self) { model in
            Text(verbatim: model.displayName).tag(model)
          }
        }
        .labelsHidden()
        .pickerStyle(.segmented)
      }

      VStack(alignment: .leading, spacing: 4) {
        Text(L("Speech language"))
        Picker("", selection: $settings.whisperLanguage) {
          ForEach(WhisperLanguage.allCases, id: \.self) { language in
            Text(verbatim: language.localizedName).tag(language)
          }
        }
        .labelsHidden()
        .pickerStyle(.menu)
      }

      VStack(alignment: .leading, spacing: 4) {
        Text(L("App language"))
        Picker("", selection: $settings.appLanguage) {
          ForEach(AppLanguage.allCases, id: \.self) { language in
            Text(verbatim: language.displayName).tag(language)
          }
        }
        .labelsHidden()
        .pickerStyle(.menu)
      }

      HStack {
        Spacer()
        Button(L("Done")) {
          NSApp.keyWindow?.close()
        }
        .keyboardShortcut(.defaultAction)
      }
    }
    .padding(16)
    .frame(width: 320)
  }
}
