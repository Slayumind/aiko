import AikoKit
import AppKit
import SwiftUI

/// The settings inside the terminal window (D-374, D-558): the menu on the place of the list of
/// sessions, as wide as it, the chosen page in a readable column on the left of the rest, and the keys
/// line of the window under both. The twin of SettingsPanel.xaml(.cs). There is no Save button: every
/// change applies at once with a short "Saved" mark (D-099, D-179). On the first run the steps of the
/// checklist stand in the place of the menu (D-616).
struct SettingsPanelView: View {
    @ObservedObject var state: SettingsState

    /// The width of the list of sessions: the menu is as wide, so the edge between them does not move.
    let listWidth: CGFloat

    /// The menu in a window too narrow for it: the page keeps a width that reads. The first run keeps
    /// its steps as wide as they were measured.
    private static let narrowMenu: CGFloat = 200
    private static let narrowWindow: CGFloat = 820

    @State private var width: CGFloat = 1000

    private var menuWidth: CGFloat { width <= Self.narrowWindow && !state.firstRun ? Self.narrowMenu : listWidth }

    var body: some View {
        HStack(spacing: 0) {
            Group {
                if state.firstRun, let checklist = state.checklist {
                    ChecklistStepsView(model: checklist)
                } else {
                    SettingsNavView(state: state)
                }
            }
            .frame(width: menuWidth)
            .overlay(alignment: .trailing) { Rule(down: true) }
            SettingsPageColumn(state: state)
        }
        .background(Theme.background)
        .environmentObject(state.keys)
        .environment(\.settingsWidth, width)
        .environment(\.settingsPageTurned, state.pageTurned)
        .environment(\.settingsPageWidth, max(0, width - menuWidth))
        .onGeometryChange(for: CGFloat.self, of: \.size.width) { width = $0 }
    }
}

/// The page in its column: the blocks are 668 wide, a wider one makes lines too long to read (D-391).
private struct SettingsPageColumn: View {
    @ObservedObject var state: SettingsState

    private static let width: CGFloat = 668

    private static let top: CGFloat = 18

    /// The first run keeps the margins its steps were measured with.
    private var side: CGFloat { state.firstRun ? 24 : Theme.pageGutter }
    private var bottom: CGFloat { state.firstRun ? 24 : 40 }

    private static let pageTop = "page top"
    private static let pageEnd = "page end"

    var body: some View {
        ZStack(alignment: .topTrailing) {
            ScrollViewReader { scroller in
                ScrollView(.vertical) {
                    // One page fades into the next on the same place.
                    ZStack(alignment: .topLeading) {
                        SettingsPageView(state: state)
                            .id(state.page.key)
                            .transition(.opacity)
                    }
                        .id(Self.pageTop)
                        .padding(.horizontal, side)
                        .padding(.top, Self.top)
                        .padding(.bottom, bottom)
                        .frame(maxWidth: state.firstRun ? Self.width : Self.width + 2 * side, alignment: .leading)
                        .frame(maxWidth: .infinity, alignment: .leading)
                    Color.clear.frame(height: 1).id(Self.pageEnd)
                }
                .scrollIndicators(.automatic)
                .onChange(of: state.page) { scroller.scrollTo(Self.pageTop, anchor: .top) }
                .onReceive(state.keys.toShow) { part in
                    // After the part is on the page with its height.
                    DispatchQueue.main.async {
                        withAnimation(Motion.curve(Motion.standard, Motion.screen)) { scroller.scrollTo(part) }
                    }
                }
                .onAppear {
                    // AIKO_TRY_SCROLL=end shows the bottom of a long page, for a snapshot.
                    // A number from 0 to 1 shows that share of it.
                    if let asked = ProcessInfo.processInfo.environment["AIKO_TRY_SCROLL"] {
                        let share = Double(asked)
                        DispatchQueue.main.asyncAfter(deadline: .now() + 1.5) {
                            scroller.scrollTo(share == nil ? Self.pageEnd : Self.pageTop, anchor: UnitPoint(x: 0, y: share ?? 1))
                        }
                    }
                }
            }
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
    }
}

/// The page the menu points at. Every page is built when it is shown and dropped when it is left,
/// as the WPF panel does with its ContentControl.
struct SettingsPageView: View {
    @ObservedObject var state: SettingsState

    var body: some View {
        switch state.page {
        case .environment(let folder):
            if state.environments.environments.contains(where: { $0.holds(folder) }) {
                EnvironmentPageView(state: state, folder: folder).id(folder)
            } else {
                GeneralPageView(state: state)
            }
        case .checklist:
            if let checklist = state.checklist {
                ChecklistPageView(state: state, model: checklist, steps: state.firstRun)
            } else {
                GeneralPageView(state: state)
            }
        case .terminal:
            TerminalPageView(state: state)
        case .personality:
            if state.environments.hasEnvironments {
                PersonalityPageView(state: state)
            } else {
                GeneralPageView(state: state)
            }
        case .privacy:
            PrivacyPageView(state: state)
        case .general:
            GeneralPageView(state: state)
        }
    }
}

/// The menu: General, the environments with the checklist row or the open slot for a second
/// one, then Window, Personality and Privacy; the groups apart by room alone (D-404), and the
/// version at the bottom.
struct SettingsNavView: View {
    @ObservedObject var state: SettingsState

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            ForEach(Array(state.navRows.enumerated()), id: \.offset) { _, row in
                entry(row)
            }

            Spacer(minLength: 8)

            Text("Aiko \(AppVersion.withCommit())")
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Lit(Theme.quietText))
                .lineLimit(1)
                .padding(.leading, Theme.pageGutter)
                .padding(.top, 8)

            // The credit the icon licence asks for (D-504). A click opens the Uicons page.
            Text(Strings.iconsCredit)
                .font(Theme.mono(Theme.textTiny))
                .foregroundStyle(Lit(Theme.quietText))
                .lineLimit(1)
                .padding(.leading, Theme.pageGutter)
                .padding(.top, 2)
                .contentShape(Rectangle())
                .onTapGesture {
                    if let url = URL(string: "https://www.flaticon.com/uicons") { NSWorkspace.shared.open(url) }
                }
                .modifier(HoverLight())
        }
        .padding(.top, 12)
        .padding(.bottom, 10)
        .frame(maxHeight: .infinity, alignment: .top)
    }

    @ViewBuilder
    private func entry(_ row: SettingsNavEntry) -> some View {
        switch row {
        case .item(let item):
            NavItemView(item: item, chosen: item.page == state.page) { state.show(item.page) }

        case .addSecondEnvironment:
            AddSecondSlot { state.openChecklist(at: .secondEnvironment) }
                .padding(.horizontal, Theme.pageGutter)
                .padding(.vertical, Theme.space6)

        case .gap:
            Color.clear.frame(height: 14)
        }
    }
}

/// One item of the side menu: the chosen one sits on a lighter plate.
private struct NavItemView: View {
    let item: SettingsNavItem
    let chosen: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: 1) {
            Text(item.title)
                .font(Theme.mono(Theme.textBody))
                .foregroundStyle(Lit(chosen ? Theme.ink : Theme.muted))
                .lineLimit(1)
                .truncationMode(.tail)

            if let note = item.note {
                // What is inside, quietly (D-558). It wraps: its last word says whether the voice is on.
                Text(note)
                    .font(Theme.mono(Theme.textSmall))
                    .foregroundStyle(Lit(Theme.quietText))
                    .fixedSize(horizontal: false, vertical: true)
            }
        }
        .padding(.horizontal, Theme.pageGutter)
        .padding(.vertical, Theme.space6)
        .frame(maxWidth: .infinity, alignment: .leading)
        .lit(hovering && !chosen)
        .background(chosen ? Theme.raised : .clear)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture(perform: pick)
    }
}

/// The steps of the first run in the place of the menu (D-616): the sign of each item, its name and
/// its answer quiet under it, the open one chosen. A locked item stands quiet with no sign until the
/// item before it is done. In a low window the open one is brought in sight.
struct ChecklistStepsView: View {
    @ObservedObject var model: ChecklistModel

    var body: some View {
        ScrollViewReader { scroller in
            ScrollView(.vertical) {
                VStack(alignment: .leading, spacing: 2) {
                    ForEach(ChecklistLayout.order, id: \.self) { item in
                        ChecklistStepRow(
                            title: ChecklistLayout.title(item),
                            status: ChecklistLayout.status(item, model.state(of: item), model.words),
                            state: model.state(of: item),
                            opened: model.opened == item) { model.open(item) }
                            .id(item)
                    }
                }
                .padding(.vertical, 12)
            }
            .scrollIndicators(.never)
            .onChange(of: model.opened) { _, opened in scroller.scrollTo(opened) }
        }
    }
}

private struct ChecklistStepRow: View {
    let title: String
    let status: String
    let state: ItemState
    let opened: Bool
    let pick: () -> Void

    @State private var hovering = false

    var body: some View {
        HStack(alignment: .top, spacing: 6) {
            ItemSign(state: state)
                .frame(minWidth: SignMark.columnWidth, minHeight: 1)
                .padding(.leading, -4)
                .padding(.top, 1)
            VStack(alignment: .leading, spacing: 1) {
                Text(title)
                    .font(Theme.mono(Theme.textBody))
                    .foregroundStyle(opened || (hovering && state != .locked) ? Theme.ink : Theme.muted)
                if !status.isEmpty {
                    Text(status)
                        .font(Theme.mono(Theme.textSmall))
                        .foregroundStyle(Lit(Theme.quietText))
                }
            }
            .lineLimit(1)
            .truncationMode(.tail)
        }
        .padding(.horizontal, 20)
        .padding(.vertical, 8)
        .frame(maxWidth: .infinity, alignment: .leading)
        .lit(hovering && state != .locked && !opened)
        .opacity(state == .locked ? Theme.offOpacity : 1)
        .background(opened ? Theme.raised : .clear)
        .contentShape(Rectangle())
        .onHoverFading { hovering = $0 }
        .onTapGesture { if state != .locked, !opened { pick() } }
    }
}

/// The empty place of environment 2: an open contour with the words for what goes in.
private struct AddSecondSlot: View {
    let press: () -> Void

    @State private var hovering = false

    var body: some View {
        Text("+ " + Strings.addSecondEnvironment)
            .font(Theme.mono(Theme.textSmall))
            .foregroundStyle(hovering ? Theme.muted : Theme.quietText)
            .lineLimit(1)
            .truncationMode(.tail)
            .padding(.horizontal, Theme.space12)
            .padding(.vertical, Theme.space8)
            .frame(maxWidth: .infinity, alignment: .leading)
            .overlay(SlotFrame().stroke(hovering ? Theme.muted : Theme.hairline, lineWidth: Theme.ruleLine))
            .contentShape(Rectangle())
            .onHoverFading { hovering = $0 }
            .onTapGesture(perform: press)
    }
}
