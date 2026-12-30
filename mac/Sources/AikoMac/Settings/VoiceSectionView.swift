import AikoKit
import SwiftUI

/// Voice input on the page of the window: the switch, the language the Mac hears, who recognises,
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
            Control.blockLabel(Strings.voiceLabel)
            SwitchRow(title: Strings.voiceToggle, isOn: state.app.voiceInput, under: Strings.voiceToggleWhat, size: Theme.textBody) { on in
                state.change { $0.voiceInput = on }
                if on { download() }
            }
            .padding(.vertical, Theme.space4)

            // The language the recogniser on this Mac hears, apart from the language of the interface (D-326).
            Control.blockLabel(Strings.voiceLanguageLabel)
            BracketChoice(
                words: [Strings.languageSystem, Strings.languageRussian, Strings.languageEnglish],
                chosen: Self.languages.firstIndex(of: state.app.voiceLanguage) ?? 0,
                size: Theme.textBody) { at in
                    if let at { state.change { $0.voiceLanguage = Self.languages[at] } }
                }
            QuietHint(Strings.voiceLanguageWhat).padding(.top, Theme.space6)

            // Who recognises: the choice, and under it only what belongs to the chosen one.
            Control.blockLabel(Strings.voiceEngineLabel)
            BracketChoice(
                words: [Strings.voiceLocalTitle, Strings.voiceCloudTitle],
                chosen: engine == .openAI ? 1 : 0,
                size: Theme.textBody) { at in pick(at == 1 ? .openAI : .local) }
            Group {
                if engine == .openAI { keyBlock } else { modelBlock }
            }
            .padding(.top, Theme.space6)
        }
        .onAppear { model.follow() }
        .onDisappear { model.leave() }
    }

    /// The engine a snapshot asks for, or the one in the settings.
    private var engine: VoiceEngine { SettingsCheck.voiceEngine ?? state.app.voiceEngine }

    private func pick(_ engine: VoiceEngine) {
        guard engine != self.engine else { return }
        state.keys.cancel()
        state.change { $0.voiceEngine = engine }
        download()
        model.readKey()
    }

    // ---- the model ----

    /// The model a snapshot asks for, or the one in the settings.
    private var chosen: SpeechModel { SettingsCheck.speechModel ?? VoiceModel.chosen(state.app.voiceLocalModel) }

    private func pick(_ speech: SpeechModel) {
        guard speech != chosen else { return }
        state.keys.cancel()
        model.stopDownload()
        state.change { $0.voiceLocalModel = speech.id }
        download()
    }

    /// Whisper starts to come once it is needed: voice is on, the Mac reads it, and Whisper is chosen.
    private func download() {
        if state.app.voiceInput && state.app.voiceEngine == .local && !chosen.inside { model.startDownload() }
    }

    /// The model: which one, what it is now and the one thing to do with it.
    private var modelBlock: some View {
        VStack(alignment: .leading, spacing: 0) {
            QuietHint(Strings.voiceLocalWhat)
            Control.sectionLabel(Strings.voiceModelLabel).padding(.top, Theme.space14).padding(.bottom, Theme.space4)
            BracketChoice(
                words: VoiceModel.local.map(\.title),
                chosen: VoiceModel.local.firstIndex(of: chosen) ?? 0,
                size: Theme.textBody) { at in if let at { pick(VoiceModel.local[at]) } }
            if chosen.inside {
                insideLine(works: model.works(chosen))
            } else {
                downloadLine
            }
        }
    }

    /// A model inside Aiko has a line and nothing to do with it. Its files can still be missing.
    private func insideLine(works: Bool) -> some View {
        QuietHint(works ? Strings.voiceModelInside : Strings.voiceModelBroken, tone: works ? Theme.muted : Theme.caution)
            .padding(.vertical, Theme.space4)
    }

    private var downloadLine: some View {
        VStack(alignment: .leading, spacing: 0) {
            // A download that stopped keeps what it has, and goes on from there.
            if model.running || (!model.ready && !model.failed && model.done > 0) {
                GeometryReader { room in
                    ZStack(alignment: .leading) {
                        Rectangle().fill(Theme.barTrack)
                        Rectangle().fill(Theme.ink)
                            .frame(width: room.size.width * CGFloat(model.done) / CGFloat(VoiceModel.whisper.bytes))
                    }
                }
                .frame(height: Theme.barThin)
                .padding(.top, Theme.space8)
                .padding(.bottom, Theme.space2)
            }
            PageLine {
                QuietHint(model.line, tone: model.failed ? Theme.caution : Theme.muted)
            } pairs: {
                // A model that is here goes only after its question.
                PagePair(SettingsKeys.model(downloading: model.running, ready: model.ready)) {
                    if model.ready && !model.running { state.keys.ask(removeModel) } else { model.act() }
                }
            }
            .padding(.vertical, Theme.space4)
            QuestionStrip(question: removeModel, words: Strings.settingsModelAsk, names: ["\(VoicePageModel.totalMegabytes)"]) {
                model.removeModel()
            }
        }
    }

    // ---- the key ----

    /// A stored key is masked, with its removal beside it; with none there is the field and saving.
    private var keyBlock: some View {
        VStack(alignment: .leading, spacing: 0) {
            QuietHint(Strings.voiceCloudWhat)
            QuietHint(Strings.voiceHonest, tone: Theme.muted).padding(.top, Theme.space8)
            Control.sectionLabel(Strings.voiceKeyLabel).padding(.top, Theme.space14).padding(.bottom, Theme.space4)
            if let mask = model.keyMask {
                PageLine {
                    QuietHint(mask, tone: Theme.muted)
                } pairs: {
                    PagePair(SettingsKeys.openAiKey(stored: true)) { state.keys.ask(removeKey) }
                }
            } else {
                SecretField(text: $model.typedKey) { model.saveKey() }
                    .frame(maxWidth: 320)
                    .onChange(of: model.typedKey) { model.typed() }
                if let problem = model.keyProblem {
                    QuietHint(problem, tone: Theme.caution).padding(.top, Theme.space4)
                }
                PagePair(savePair) { model.saveKey() }
                    .padding(.top, Theme.space6)
            }
            QuestionStrip(question: removeKey, words: Strings.settingsKeyAsk) { model.removeKey() }
            QuietHint(Strings.voiceKeyWhere).padding(.top, Theme.space6)
        }
    }

    /// Saving waits, quiet, while the field holds what is not a key.
    private var savePair: KeyPair {
        let pair = SettingsKeys.openAiKey(stored: false)
        return model.keyIsWrong ? KeyPair(pair.key, pair.verb, tone: .closed) : pair
    }
}

/// What the voice part of the page shows of the download and the key. The download outlives the
/// page; while the page is shown it follows it.
@MainActor
final class VoicePageModel: ObservableObject {
    static let totalMegabytes = VoiceModel.megabytes(VoiceModel.whisper.bytes)

    @Published private(set) var running = false
    @Published private(set) var done: Int64 = 0
    @Published private(set) var line = ""
    @Published private(set) var ready = false
    @Published private(set) var failed = false
    @Published private(set) var keyMask: String?
    @Published private(set) var keyProblem: String?
    @Published private(set) var keyIsWrong = false
    @Published var typedKey = ""

    func follow() {
        ModelDownload.changed = { [weak self] in self?.showModel() }
        showModel()
        readKey()
    }

    func leave() {
        ModelDownload.changed = nil
    }

    /// Whether a model inside Aiko starts.
    func works(_ model: SpeechModel) -> Bool {
        LocalEngines.ready(model) && LocalEngines.bytes(of: model) == model.bytes
    }

    func stopDownload() {
        ModelDownload.stop()
    }

    func startDownload() {
        ModelDownload.start()
        showModel()
    }

    /// Stops a download or starts one. A model that is here goes only through its question.
    func act() {
        if ModelDownload.running {
            ModelDownload.stop()
        } else {
            ModelDownload.start()
        }
        showModel()
    }

    func removeModel() {
        ModelDownload.remove()
        showModel()
    }

    private func showModel() {
        ready = ModelDownload.modelBytes == VoiceModel.whisper.bytes
        running = ModelDownload.running
        done = ModelDownload.done
        let megabytes = VoiceModel.megabytes(done)
        failed = !ready && !running && (ModelDownload.problem.map { $0 != "stopped" } ?? false)
        line = ready ? Strings.format(Strings.voiceModelReady, Self.totalMegabytes)
            : running ? Strings.format(Strings.voiceModelDownloaded, megabytes, Self.totalMegabytes)
            : failed ? Strings.voiceModelFailed
            : done > 0 ? Strings.format(Strings.voiceModelStopped, megabytes, Self.totalMegabytes)
            : Strings.format(Strings.voiceModelWillDownload, Self.totalMegabytes)
    }

    func readKey() {
        keyMask = VoiceKey.load().map(VoiceModel.maskKey)
    }

    /// Another letter in the field: what was wrong with the last try is over.
    func typed() {
        keyProblem = nil
        keyIsWrong = false
    }

    /// Saves the key typed in the field. A key that does not fit stays there, to be put right.
    func saveKey() {
        guard let key = VoiceModel.cleanKey(typedKey) else {
            keyProblem = Strings.voiceKeyBad
            keyIsWrong = true
            return
        }

        guard VoiceKey.save(key) else {
            keyProblem = Strings.voiceKeyNotSaved
            return
        }

        typedKey = ""
        readKey()
    }

    func removeKey() {
        VoiceKey.remove()
        readKey()
    }
}
