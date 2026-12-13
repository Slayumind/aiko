import AikoKit
import SwiftUI

/// Voice input on the page of the window: the switch, the language Whisper hears, who recognises,
/// the model and the key (D-313, D-315, D-321). The voice part of Settings/TerminalPage.xaml(.cs).
/// The size of the model is on the page before anything downloads, and the line about OpenAI
/// stands next to the choice, not in the help.
struct VoiceSectionView: View {
    @ObservedObject var state: SettingsState
    @StateObject private var model = VoicePageModel()
    @StateObject private var removeModel = SettingsQuestion(Strings.settingsKeyRemoveModel)
    @StateObject private var removeKey = SettingsQuestion(Strings.settingsKeyRemoveKey)

    private static let languages: [AikoLanguage] = [.system, .russian, .english]

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Control.sectionLabel(Strings.voiceLabel).padding(.top, 22).padding(.bottom, 8)
            SwitchRow(title: Strings.voiceToggle, isOn: state.app.voiceInput) { on in
                state.change { $0.voiceInput = on }
                if on && state.app.voiceEngine == .local { model.startDownload() }
            }
            Control.rowHint(Strings.voiceToggleWhat).padding(.top, 6)

            // The language Whisper hears, apart from the language of the interface (D-326).
            Control.sectionLabel(Strings.voiceLanguageLabel).padding(.top, 22).padding(.bottom, 4)
            Control.rowHint(Strings.voiceLanguageWhat).padding(.bottom, 8)
            BracketChoice(
                words: [Strings.languageSystem, Strings.languageRussian, Strings.languageEnglish],
                chosen: Self.languages.firstIndex(of: state.app.voiceLanguage) ?? 0) { at in
                    if let at { state.change { $0.voiceLanguage = Self.languages[at] } }
                }

            Control.sectionLabel(Strings.voiceEngineLabel).padding(.top, 22).padding(.bottom, 8)
            Tick(isOn: engine == .local, title: Strings.voiceLocalTitle, under: Strings.voiceLocalWhat, underTone: Theme.muted, medium: true) {
                pick(.local)
            }
            modelBlock.padding(.leading, Tick.indent).padding(.top, 10)

            Tick(isOn: engine == .openAI, title: Strings.voiceCloudTitle, under: Strings.voiceCloudWhat, underTone: Theme.muted, medium: true) {
                pick(.openAI)
            }
            .padding(.top, 18)
            if engine == .openAI {
                keyBlock.padding(.leading, Tick.indent).padding(.top, 12)
            }
        }
        .onAppear { model.follow() }
        .onDisappear { model.leave() }
    }

    /// The engine a snapshot asks for, or the one in the settings.
    private var engine: VoiceEngine { SettingsCheck.voiceEngine ?? state.app.voiceEngine }

    private func pick(_ engine: VoiceEngine) {
        guard engine != self.engine else { return }
        state.change { $0.voiceEngine = engine }
        if state.app.voiceInput && engine == .local { model.startDownload() }
        model.readKey()
    }

    // ---- the model ----

    /// One line and one pair: what the model is now and the thing to do with it.
    private var modelBlock: some View {
        VStack(alignment: .leading, spacing: 0) {
            if model.running {
                GeometryReader { room in
                    ZStack(alignment: .leading) {
                        Rectangle().fill(Theme.raised)
                        Rectangle().fill(Theme.ink)
                            .frame(width: room.size.width * CGFloat(model.done) / CGFloat(VoiceModel.bytes))
                    }
                }
                .frame(height: 4)
            }
            PageLine {
                Control.rowHint(model.line)
            } pairs: {
                // A model that is here goes only after its question.
                PagePair(SettingsKeys.model(downloading: model.running, ready: model.ready)) {
                    if model.ready && !model.running { state.keys.ask(removeModel) } else { model.act() }
                }
            }
            .padding(.top, 8)
            QuestionStrip(question: removeModel, words: Strings.settingsModelAsk, names: ["\(VoicePageModel.totalMegabytes)"]) {
                model.act()
            }
        }
    }

    // ---- the key ----

    private var keyBlock: some View {
        VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 0) {
                Rectangle().fill(Theme.caution).frame(width: 2)
                Text(Strings.voiceHonest)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.leading, 10)
                    .frame(maxWidth: .infinity, alignment: .leading)
            }
            .fixedSize(horizontal: false, vertical: true)

            HStack(spacing: 0) {
                Control.rowHint(Strings.voiceKeyLabel).fixedSize().padding(.trailing, 10)
                Group {
                    if let mask = model.keyMask {
                        Text(mask)
                            .font(Theme.mono(Theme.textTiny))
                            .foregroundStyle(Theme.ink)
                            .frame(maxWidth: .infinity, alignment: .leading)
                    } else {
                        SecureField("", text: $model.typedKey)
                            .textFieldStyle(.plain)
                            .font(Theme.mono(Theme.textTiny))
                            .foregroundStyle(Theme.ink)
                            .onSubmit { model.keyAction() }
                    }
                }
                .padding(.horizontal, 8)
                .padding(.vertical, 5)
                .background(Theme.raised)
                .overlay(Rectangle().strokeBorder(Theme.hairline, lineWidth: Theme.iconLine))
                // Saves the key typed in the field; a stored key goes only after its question.
                PagePair(SettingsKeys.openAiKey(stored: model.keyMask != nil)) {
                    if model.keyMask != nil { state.keys.ask(removeKey) } else { model.keyAction() }
                }
                .padding(.leading, 16)
            }
            .padding(.top, 12)

            if let problem = model.keyProblem {
                Text(problem)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.destructive)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 6)
            }
            Control.rowHint(Strings.voiceKeyWhere).padding(.top, 6)
            QuestionStrip(question: removeKey, words: Strings.settingsKeyAsk) { model.keyAction() }
        }
    }
}

/// What the voice part of the page shows of the download and the key. The download outlives the
/// page; while the page is shown it follows it.
@MainActor
final class VoicePageModel: ObservableObject {
    static let totalMegabytes = VoiceModel.megabytes(VoiceModel.bytes)

    @Published private(set) var running = false
    @Published private(set) var done: Int64 = 0
    @Published private(set) var line = ""
    @Published private(set) var ready = false
    @Published private(set) var keyMask: String?
    @Published private(set) var keyProblem: String?
    @Published var typedKey = ""

    func follow() {
        ModelDownload.changed = { [weak self] in self?.showModel() }
        showModel()
        readKey()
    }

    func leave() {
        ModelDownload.changed = nil
    }

    func startDownload() {
        ModelDownload.start()
        showModel()
    }

    func act() {
        if ModelDownload.running {
            ModelDownload.stop()
        } else if ModelDownload.modelBytes == VoiceModel.bytes {
            ModelDownload.remove()
        } else {
            ModelDownload.start()
        }
        showModel()
    }

    private func showModel() {
        ready = ModelDownload.modelBytes == VoiceModel.bytes
        running = ModelDownload.running
        done = ModelDownload.done
        let megabytes = VoiceModel.megabytes(done)
        let failed = ModelDownload.problem.map { $0 != "stopped" } ?? false
        line = ready ? Strings.format(Strings.voiceModelReady, Self.totalMegabytes)
            : running ? Strings.format(Strings.voiceModelDownloaded, megabytes, Self.totalMegabytes)
            : failed ? Strings.voiceModelFailed
            : done > 0 ? Strings.format(Strings.voiceModelStopped, megabytes, Self.totalMegabytes)
            : Strings.format(Strings.voiceModelWillDownload, Self.totalMegabytes)
    }

    func readKey() {
        keyMask = VoiceKey.load().map(VoiceModel.maskKey)
    }

    func keyAction() {
        keyProblem = nil
        if VoiceKey.stored {
            VoiceKey.remove()
        } else if let key = VoiceModel.cleanKey(typedKey) {
            if !VoiceKey.save(key) { keyProblem = Strings.voiceKeyNotSaved }
        } else {
            keyProblem = Strings.voiceKeyBad
        }
        typedKey = ""
        readKey()
    }
}
