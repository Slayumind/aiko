import AikoKit
import SwiftUI

/// One tab of an environment in the title bar (D-376, D-535): its name, the limit closer to its
/// end, named only near the end (D-569), and the sessions that want attention. The twin of TabView
/// in TerminalView.cs.
struct TabItem: Equatable {
    let name: String
    let selected: Bool
    let waiting: Int
    let limit: LimitBadge?
    var done = 0
    var stopped = 0

    var tone: LimitTone { limit?.tone ?? .unknown }
}

/// The title bar of the terminal window, the twin of TerminalPanel.TitleBar.cs (D-535): one row of
/// tabs, the environments, a line from top to bottom and the sections of the Office; then the
/// search and the settings. The window buttons of the Mac stand where Windows has its own three, on
/// the other side.
struct TitleBarView: View {
    @ObservedObject var state: TerminalState

    /// The height of the bar, as TerminalPanel.BarHeight.
    static let height: CGFloat = 44

    /// Room for the three window buttons of the Mac on the left.
    static let windowButtons: CGFloat = 76

    /// The sections of the Office in the order of the row, with the icons of the set. Read anew
    /// each time, so the words follow the language.
    static var sections: [TitleSection] {
        [
            TitleSection(page: .today, icon: "play", word: Strings.officeToday),
            TitleSection(page: .roadmap, icon: "flag", word: Strings.officeRoadmap),
            TitleSection(page: .decks, icon: "cards-blank", word: Strings.officeDecks),
            TitleSection(page: .archive, icon: "box", word: Strings.archiveTitle),
        ]
    }

    @Namespace private var tabs

    var body: some View {
        HStack(spacing: 0) {
            Color.clear.frame(width: Self.windowButtons)
            HStack(spacing: 0) {
                ForEach(state.tabs, id: \.name) { tab in
                    environmentTab(tab)
                }
                // The line between the environments and the Office: from the top of the window to
                // the line under the bar, as thick as the frames. It has no room of its own, so the
                // ground of a chosen tab on either side touches it (D-541).
                Rectangle()
                    .fill(Theme.hairline)
                    .frame(width: 1)
                    .padding(.bottom, 1)
                ForEach(Self.sections) { section in
                    sectionTab(section)
                }
            }
            Spacer(minLength: 8)
            // The search finds sessions: it stands only while they are shown.
            if state.office == nil && !state.settingsOpen {
                BarButton(tip: Strings.officeSearchTip, action: { state.onSearch?() }) {
                    LineMark(data: BarMarks.search)
                }
            }
            BarButton(tip: state.settingsOpen ? Strings.settingsCloseTip : Strings.settings, lit: state.settingsOpen,
                      action: { state.onSettings?() }) {
                // 12 with the line of the set, as the magnifier (D-512).
                Glyph(path: BarMarks.gear, name: "bar-gear", .small)
            }
            .overlay(alignment: .topTrailing) {
                // A quiet dot while a newer version is out (D-391); the General page says which.
                if state.updateDot {
                    Circle().fill(Theme.positive).frame(width: 6, height: 6)
                        .padding(.top, 6).padding(.trailing, 11)
                        .allowsHitTesting(false)
                }
            }
        }
        .padding(.trailing, 8)
        .frame(height: Self.height)
        .background(Theme.background)
        .overlay(alignment: .bottom) { Rule() }
        .animation(Motion.reduceMotion ? nil : Motion.curve(Motion.standard, Motion.hover), value: state.environment)
        .animation(Motion.reduceMotion ? nil : Motion.curve(Motion.standard, Motion.hover), value: state.office)
        .limitTint(state.limitStep)
    }

    private var side: CGFloat { state.form == .letters ? 6 : 12 }

    /// The tab of an environment, as EnvironmentTab on Windows: its name as much as fits
    /// (TitleTabs), the limit closer to its end in the colour of its tone, and the sessions that
    /// want attention. In a small room a tab that is not chosen first keeps only its name, then
    /// goes; the chosen one stays. The pointer resting on it opens the card of its limits.
    private func environmentTab(_ tab: TabItem) -> some View {
        let lit = tab.selected && state.office == nil
        return Button { state.onEnvironment?(tab.name) } label: {
            Group {
                if tab.selected {
                    tabFace(tab, lit: lit, bare: false)
                } else {
                    ViewThatFits(in: .horizontal) {
                        tabFace(tab, lit: lit, bare: false)
                        tabFace(tab, lit: lit, bare: true)
                        Color.clear.frame(width: 0)
                    }
                }
            }
            .frame(maxHeight: .infinity)
            .background {
                if lit {
                    Rectangle().fill(Theme.raised).matchedGeometryEffect(id: "chosen", in: tabs)
                }
            }
            .contentShape(Rectangle())
            // Under the mouse the name and the icon grow brighter, as everywhere (D-540).
            .modifier(HoverLight())
        }
        .buttonStyle(.plain)
        .padding(.bottom, 1)
        .layoutPriority(tab.selected ? 1 : 0)
        .onHover { inside in state.onTabHover?(tab.name, inside) }
        .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .global) }) { frame in
            state.tabFrames[tab.name] = frame
        }
        .animation(Motion.curve(Motion.standard, Motion.screen), value: tab)
    }

    /// The name and its number are one line of text, so they stand on one baseline; one weight for
    /// every tab, so a tab keeps its width when it is chosen and the plate lands on it.
    private func tabFace(_ tab: TabItem, lit: Bool, bare: Bool) -> some View {
        HStack(spacing: 0) {
            label(tab, lit: lit, bare: bare)
                .lineLimit(1)
                .truncationMode(.tail)
            if !bare {
                TabMark(look: .waiting, count: tab.waiting)
                TabMark(look: .done, count: tab.done)
                TabMark(look: .stopped, count: tab.stopped)
            }
        }
        .padding(.horizontal, side)
        .fixedSize(horizontal: !tab.selected, vertical: false)
    }

    private func label(_ tab: TabItem, lit: Bool, bare: Bool) -> Text {
        let name = Text(TitleTabs.label(tab.name, state.form))
            .font(Theme.mono(Theme.textBody, weight: .medium))
            .foregroundStyle(Lit(lit ? LimitTint.name(state.limitStep) : Theme.muted))
        if let limit = tab.limit?.label(state.form, Date()), !bare {
            // Named only near the end of the limit (D-569), in its colour from 70 and 90.
            let tone = tab.tone == .caution || tab.tone == .critical ? Theme.tone(tab.tone) : Theme.muted
            return name + Text(" \(limit)").font(Theme.mono(Theme.textTiny)).foregroundStyle(Lit(tone))
        }
        return name
    }

    /// The tab of a section of the Office: its icon, and its word in a wide window; the word goes
    /// to the tip when there is no room for it.
    private func sectionTab(_ section: TitleSection) -> some View {
        let lit = state.office == section.page || (section.page == .decks && state.office == .deck)
        let words = TitleTabs.sectionWords(state.form)
        return Button { state.onSection?(section.page) } label: {
            HStack(spacing: 8) {
                Glyph(section.icon, .small, lit ? Theme.ink : Theme.muted)
                if words {
                    Text(section.word)
                        .font(Theme.mono(Theme.textBody, weight: .medium))
                        .foregroundStyle(Lit(lit ? Theme.ink : Theme.muted))
                        .lineLimit(1)
                }
            }
            .padding(.horizontal, side)
            .frame(maxHeight: .infinity)
            .background {
                if lit {
                    Rectangle().fill(Theme.raised).matchedGeometryEffect(id: "chosen", in: tabs)
                }
            }
            .contentShape(Rectangle())
            // Under the mouse the name and the icon grow brighter, as everywhere (D-540).
            .modifier(HoverLight())
        }
        .buttonStyle(.plain)
        .padding(.bottom, 1)
        .fixedSize(horizontal: true, vertical: false)
        .tip(words ? "" : section.word)
    }
}

/// A section of the Office among the tabs: its screen, its icon and its word.
struct TitleSection: Identifiable {
    let page: OfficePage
    let icon: String
    let word: String

    var id: OfficePage { page }
}

/// One mark of the sessions that want attention on a tab, as TabMarks.cs: a sign and its number.
/// It unfolds when the first such session comes and folds when the last one goes.
private struct TabMark: View {
    let look: StatusLook
    let count: Int

    var body: some View {
        if count > 0 {
            HStack(spacing: 4) {
                StatusSign(look: look).frame(width: 12, height: 12)
                Text("\(count)")
                    .font(Theme.mono(Theme.textTiny))
                    .foregroundStyle(Theme.ink)
                    .frame(minWidth: 7, alignment: .leading)
            }
            .padding(.leading, 8)
            .transition(.opacity.combined(with: .scale(scale: 0.6, anchor: .leading)))
        }
    }
}

/// A button of the bar, as BarButton on Windows: under the mouse its mark grows brighter (D-540).
/// While what it opens is open, a plate reaches from the top of the window to the line under the
/// bar, as on the tabs.
struct BarButton<Mark: View>: View {
    let tip: String
    var width = Theme.actionTitle
    var lit = false
    var trailing: CGFloat = 4
    let action: () -> Void
    @ViewBuilder let mark: () -> Mark

    @State private var hovered = false

    var body: some View {
        Button(action: action) {
            mark()
                .frame(width: width)
                .frame(maxHeight: .infinity)
                .lit(hovered)
                .background(Theme.raised.opacity(lit ? 1 : 0))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .padding(.trailing, trailing)
        .padding(.bottom, 1)
        .onHoverFading { hovered = $0 }
        .tip(tip)
    }
}
