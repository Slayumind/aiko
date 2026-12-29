import AikoKit
import SwiftUI

/// Aiko's personality (D-207). One switch per environment turns on all of Aiko there: her
/// character, her skills and her memory (D-285). The memory itself stands under the switches. The
/// face and the temperament are one choice for all environments. A sample answer shows what the
/// temperament means, so nobody has to guess from a word.
///
/// The twin of Settings/PersonalityPage.xaml(.cs).
struct PersonalityPageView: View {
    @ObservedObject var state: SettingsState

    /// Her face at the title: another one when the person changes her temperament.
    @State private var mood = AikoMood.neutral

    /// A commit Aiko would write for the sample fix. It is English in every language, like any
    /// commit.
    private static let sampleCommit = "Round reset countdown to the nearest minute"

    private static var about: [String: String] {
        [
        "copy": Strings.skillAikoCopy,
        "interface": Strings.skillAikoInterface,
        "release-gate": Strings.skillAikoReleaseGate,
        "docs-hygiene": Strings.skillAikoDocsHygiene,
        "playtest": Strings.skillAikoPlaytest,
        "polishing": Strings.skillAikoPolishing,
        "blender-to-unity": Strings.skillAikoBlenderToUnity,
        "texturing": Strings.skillAikoTexturing,
        "glb-for-web": Strings.skillAikoGlbForWeb,
        "palette": Strings.skillAikoPalette,
        "gamedesign-research": Strings.skillAikoGamedesignResearch,
        "balance": Strings.skillAikoBalance,
        "calendar": Strings.skillAikoCalendar,
         "drive": Strings.skillAikoDrive,
         "envoy": Strings.skillAikoEnvoy,
         "roadmap": Strings.skillAikoRoadmap,
         "pulse": Strings.skillAikoPulse,
         "work-cycle": Strings.skillAikoWorkCycle,
         "git-flow": Strings.skillAikoGitFlow,
         "research": Strings.skillAikoResearch]
    }

    private static let temperaments: [Temperament] = [.quiet, .normal, .bright, .musou]

    private var aikoIsOnSomewhere: Bool { state.environments.environments.contains(where: \.persona) }

    /// A story in four parts (D-558): where she is on, her character, what she remembers, what she
    /// can do.
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            // Where the head has no room beside the face, it stands under it.
            ViewThatFits(in: .horizontal) {
                HStack(spacing: Theme.space14) { face }
                VStack(alignment: .leading, spacing: Theme.space10) { face }
            }

            Control.blockLabel(Strings.sectionWhereAikoIsOn)
            environments
            QuietHint(Strings.aikoOnNote).padding(.top, Theme.space4)

            Control.blockLabel(Strings.sectionCharacter)
            // The same word in every language, with a plain gloss after it (D-421).
            BracketChoice(
                words: [Strings.temperamentQuiet, Strings.temperamentNormal, Strings.temperamentBright, Strings.temperamentMusou],
                chosen: Self.temperaments.firstIndex(of: state.persona.temperament)) { at in
                    if let at { pickTemperament(Self.temperaments[at]) }
                }
            QuietHint(temperamentAbout).padding(.top, Theme.space4)

            sample.padding(.top, 24)

            // The memory itself: quotas, facts and what a person may do to them.
            MemoryBlockView()

            VStack(alignment: .leading, spacing: 0) {
                Control.blockLabel(Strings.format(Strings.sectionCanDo, SkillCatalog.all.count))
                skills
            }
            .opacity(aikoIsOnSomewhere ? 1 : Theme.offOpacity)
            QuietHint(Strings.skillsWhere).padding(.top, Theme.space14)
        }
    }

    @ViewBuilder private var face: some View {
        ChibiFace(mood: mood)
        PageHead(title: Strings.navPersonality)
    }

    // ---- where Aiko is on ----

    /// One switch per environment. It turns on all of Aiko there: her character, her skills and
    /// her memory are parts of one thing and are not switched apart (D-285).
    private var environments: some View {
        VStack(alignment: .leading, spacing: 0) {
            ForEach(Array(SettingsNav.ordered(state.environments, .macOS, Store.home).enumerated()), id: \.offset) { _, environment in
                environmentRow(environment)
            }
        }
    }

    private func environmentRow(_ environment: AikoEnvironment) -> some View {
        let name = environment.name
        let folder = environment.configDirectories.first ?? ""
        let ownStyle = environment.persona ? ClaudeSettingsFile.userOutputStyle(folder) : nil

        return VStack(alignment: .leading, spacing: 0) {
            Tick(isOn: environment.persona, title: name, size: Theme.textBody, aside: state.plan(of: folder)) {
                setPersona(name, !environment.persona)
            }

            Reveal(isOpen: ownStyle != nil) {
                QuietHint(Strings.format(Strings.personaOwnStyle, ownStyle ?? ""), tone: Theme.caution)
                    .padding(.leading, Tick.indent)
            }
        }
        .padding(.vertical, Theme.space4)
    }

    private func setPersona(_ environment: String, _ on: Bool) {
        state.editor.commit(
            EnvironmentEdits.setPersona(state.environments, environment, on),
            on ? "turned Aiko on" : "turned Aiko off")

        // The lines under the switches say what the memory does, so whoever turned her on here
        // has been told and is not shown this page again on the next start.
        if on && !state.app.memoryShown {
            state.change { $0.memoryShown = true }
        }
    }

    // ---- temperament ----

    private func pickTemperament(_ temperament: Temperament) {
        var next = state.persona
        next.temperament = temperament
        state.savePersona(next)
        mood = FaceShuffle.next(mood, roll: .random(in: 0..<1))

        // The persona text changed, so installed plugins take it for the next session.
        PluginSync.personaChanged()
    }

    private var temperamentAbout: String {
        switch state.persona.temperament {
        case .quiet: return Strings.temperamentQuietAbout
        case .bright: return Strings.temperamentBrightAbout
        case .musou: return Strings.temperamentMusouAbout
        case .normal: return Strings.temperamentNormalAbout
        }
    }

    private var reply: (open: String, body: String, close: String) {
        switch state.persona.temperament {
        case .quiet: return ("", Strings.sampleBody, Strings.sampleCloseQuiet)
        case .bright: return (Strings.sampleOpenBright, Strings.sampleBodyBright, Strings.sampleCloseBright)
        case .musou:
            return (Strings.sampleOpenMusou,
                    Strings.sampleBody + Strings.sampleBodyMusouTail,
                    Strings.sampleCloseMusou)
        case .normal: return (Strings.sampleOpenNormal, Strings.sampleBody, Strings.sampleCloseNormal)
        }
    }

    /// Her own words are leaned and quieter than the work between them, as in the terminal.
    private var sample: some View {
        let answer = reply

        return TitledFrame {
            Text(Strings.sectionSampleReply)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.quietText)
        } content: {
            VStack(alignment: .leading, spacing: 10) {
                chat("> " + Strings.sampleQuestion)
                if !answer.open.isEmpty { chat(answer.open, leaned: true) }
                chat(answer.body, Theme.ink)
                chat(answer.close, leaned: true)
                (Text(Strings.sampleCommit + " ").foregroundColor(Theme.quietText) + Text(Self.sampleCommit).foregroundColor(Theme.muted))
                    .font(Theme.mono(Theme.textSmall))
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, Theme.space2)
            }
        }
        .fixedSize(horizontal: false, vertical: true)
    }

    private func chat(_ text: String, _ colour: Color = Theme.muted, leaned: Bool = false) -> some View {
        Text(text)
            .font(leaned ? Font(Theme.leaned(Theme.monoFont(Theme.textBody)) as CTFont) : Theme.mono(Theme.textBody))
            .foregroundStyle(colour)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }

    // ---- skills ----

    /// The skills themselves. They are one plugin in Claude Code and come and go together
    /// (D-237), in every environment where Aiko is on (D-285).
    private var skills: some View {
        VStack(alignment: .leading, spacing: 0) {
            ForEach(Array(SkillCatalog.groups.enumerated()), id: \.offset) { _, group in
                Text("\(group.domain == .projects ? Strings.skillDomainProjects : Strings.skillDomainGames) · \(group.skills.count)")
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.muted)
                    .padding(.top, Theme.space14)
                    .padding(.bottom, Theme.space4)

                ForEach(group.skills, id: \.self) { skill in
                    NameLine {
                        Control.rowName(SkillCatalog.call(skill))
                        QuietHint(Self.about[skill] ?? "")
                    }
                    .padding(.vertical, Theme.space4)
                }
            }
        }
    }
}

/// The chibi of Aiko (D-558, D-656). It is still until the page gives it another face, picked by
/// FaceShuffle, when something about her changes: then the old one fades out and the new one in. No
/// timer. With motion turned off in macOS the new face comes at once. The twin of ChibiFace.cs.
struct ChibiFace: View {
    /// As tall as the head of a page, and large enough for the brows and the blush.
    private static let size: CGFloat = 44

    var mood = AikoMood.neutral

    @State private var drawn: AikoMood?
    @State private var shown = true

    var body: some View {
        FaceView(mood: drawn ?? mood, size: Self.size)
            .opacity(shown ? 1 : 0)
            .onAppear { if drawn == nil { drawn = mood } }
            .task(id: mood) { await turn(to: mood) }
    }

    private func turn(to next: AikoMood) async {
        guard let drawn, drawn != next else { return }
        guard !Motion.reduceMotion else {
            self.drawn = next
            return
        }
        withAnimation(Motion.curve(Motion.standard, FaceShuffle.fade)) { shown = false }
        try? await Task.sleep(for: .seconds(FaceShuffle.fade))

        // One more face came on the way: its own task goes on from here.
        guard !Task.isCancelled else { return }
        self.drawn = next
        withAnimation(Motion.curve(Motion.standard, FaceShuffle.fade)) { shown = true }
    }
}
