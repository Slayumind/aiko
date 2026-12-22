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
            HStack(spacing: 10) {
                ChibiFace(size: 26)
                Control.pageTitle(Strings.navPersonality)
            }

            Control.sectionLabel(Strings.sectionWhereAikoIsOn).padding(.top, 18).padding(.bottom, 8)
            environments
            Control.rowHint(Strings.aikoOnNote).padding(.top, 8)

            Control.sectionLabel(Strings.sectionCharacter).padding(.top, 22).padding(.bottom, 8)
            // The same word in every language, with a plain gloss after it (D-421).
            BracketChoice(
                words: [Strings.temperamentQuiet, Strings.temperamentNormal, Strings.temperamentBright, Strings.temperamentMusou],
                chosen: Self.temperaments.firstIndex(of: state.persona.temperament)) { at in
                    if let at { pickTemperament(Self.temperaments[at]) }
                }
            Control.rowHint(temperamentAbout).padding(.top, 8)

            Control.sectionLabel(Strings.sectionSampleReply).padding(.top, 22).padding(.bottom, 8)
            sample
            commitLine.padding(.top, 8)

            // The memory itself: quotas, facts and what a person may do to them.
            MemoryBlockView().padding(.top, 22)

            Control.sectionLabel(Strings.format(Strings.sectionCanDo, SkillCatalog.all.count)).padding(.top, 22)
            skills
            Control.rowHint(Strings.skillsWhere).padding(.top, 10)
        }
    }

    // ---- where Aiko is on ----

    /// One switch per environment. It turns on all of Aiko there: her character, her skills and
    /// her memory are parts of one thing and are not switched apart (D-285).
    private var environments: some View {
        RowsBox {
            ForEach(Array(SettingsNav.ordered(state.environments, .macOS, Store.home).enumerated()),
                    id: \.offset) { at, environment in
                environmentRow(environment, first: at == 0)
            }
        }
    }

    private func environmentRow(_ environment: AikoEnvironment, first: Bool) -> some View {
        let name = environment.name
        let folder = environment.configDirectories.first ?? ""
        let plan = state.plan(of: folder)
        let ownStyle = environment.persona ? ClaudeSettingsFile.userOutputStyle(folder) : nil

        return VStack(alignment: .leading, spacing: 0) {
            HStack(spacing: 8) {
                Text(name)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.ink)
                    .lineLimit(1)
                if !plan.isEmpty { Chip(text: plan) }
                Spacer(minLength: 12)

                // A screen reader hears the environment, because the switch itself has no word
                // on it.
                AikoSwitch(isOn: environment.persona) { setPersona(name, $0) }
                    .accessibilityElement()
                    .accessibilityLabel(name)
                    .accessibilityValue(environment.persona ? "1" : "0")
                    .accessibilityAddTraits(.isToggle)
                    .accessibilityAction { setPersona(name, !environment.persona) }
            }

            Reveal(isOpen: ownStyle != nil) {
                Text(Strings.format(Strings.personaOwnStyle, ownStyle ?? ""))
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Theme.caution)
                    .fixedSize(horizontal: false, vertical: true)
                    .padding(.top, 4)
            }
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .overlay(alignment: .top) { if !first { Control.hairline() } }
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

    private var sample: some View {
        let answer = reply

        return VStack(alignment: .leading, spacing: 10) {
            HStack {
                Spacer(minLength: 40)
                Text(Strings.sampleQuestion)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(Theme.ink)
                    .padding(.horizontal, 10)
                    .padding(.vertical, 7)
                    .background(Theme.raised)
                    .frame(maxWidth: 380, alignment: .trailing)
            }

            if !answer.open.isEmpty {
                chat(answer.open, Theme.voiceInk)
            }
            chat(answer.body, Theme.ink)
            chat(answer.close, Theme.voiceInk)
        }
        .padding(.horizontal, 12)
        .padding(.vertical, 10)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(Theme.background)
        .overlay(
            Rectangle()
                .strokeBorder(Theme.hairline, lineWidth: Theme.iconLine))
    }

    /// The colour comes in rather than being set here and overridden from outside: a Text that
    /// already has a foreground style keeps it, and her own words would come out the same grey as
    /// the work in the middle.
    private func chat(_ text: String, _ colour: Color) -> some View {
        Text(text)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(colour)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: .infinity, alignment: .leading)
    }

    private var commitLine: some View {
        VStack(alignment: .leading, spacing: 2) {
            Control.rowHint(Strings.sampleCommit)
            Text(Self.sampleCommit)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(Theme.ink)
        }
    }

    // ---- skills ----

    /// The skills themselves. They are one plugin in Claude Code and come and go together
    /// (D-237), in every environment where Aiko is on (D-285).
    private var skills: some View {
        VStack(alignment: .leading, spacing: 0) {
            ForEach(Array(SkillCatalog.groups.enumerated()), id: \.offset) { _, group in
                Control.sectionLabel(
                    "\(group.domain == .projects ? Strings.skillDomainProjects : Strings.skillDomainGames)"
                        + " · \(group.skills.count)")
                    .padding(.top, 12)
                    .padding(.bottom, 2)

                // Plain lines, no frame: the call in ink, what it does under it.
                ForEach(group.skills, id: \.self) { skill in
                    VStack(alignment: .leading, spacing: 2) {
                        Control.rowName(SkillCatalog.call(skill))
                        Control.rowHint(Self.about[skill] ?? "")
                    }
                    .padding(.vertical, 5)
                }
            }
        }
        .opacity(aikoIsOnSomewhere ? 1 : Theme.offOpacity)
    }
}

/// The chibi of Aiko (D-558, D-656). It is still until the page gives it another face, picked by
/// FaceShuffle, when something about her changes: then the old one fades out and the new one in. No
/// timer. With motion turned off in macOS the new face comes at once. The twin of ChibiFace.cs.
struct ChibiFace: View {
    let size: CGFloat
    var face = AikoFace.fresh

    @State private var drawn: AikoFace?
    @State private var shown = true

    var body: some View {
        FaceView(face: drawn ?? face, size: size)
            .opacity(shown ? 1 : 0)
            .onAppear { if drawn == nil { drawn = face } }
            .task(id: face) { await turn(to: face) }
    }

    private func turn(to next: AikoFace) async {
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
