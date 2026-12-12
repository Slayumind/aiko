import AikoKit
import AppKit
import SwiftUI

/// The list of sessions (D-557), the twin of TerminalPanel.SessionList.cs: the folders, and in each
/// row the state sign at the left, the name and the time at the right. The chosen row has the ground
/// of the list from edge to edge.
struct SessionListView: View {
    @ObservedObject var state: TerminalState

    /// Where each row stands in the list, for the drag.
    @State private var frames: [String: CGRect] = [:]

    /// The row being dragged, how far the pointer went, and where it would land.
    @State private var drag: (id: String, ids: [String], moved: CGSize, to: Int)?

    /// The copy settles into its place before the list takes the new order.
    @State private var landing = false

    var body: some View {
        ScrollView {
            LazyVStack(alignment: .leading, spacing: 0) {
                ForEach(state.groups, id: \.folder) { group in
                    GroupHeader(group: group, state: state)
                    ForEach(group.rows, id: \.id) { row in
                        SessionRowView(row: row, chosen: row.id == state.chosen, state: state)
                            .opacity(drag?.id == row.id ? RowDragLook.pale : 1)
                            .offset(y: shift(row.id))
                            .background(GeometryReader { place in
                                Color.clear.preference(key: RowFrames.self, value: [row.id: place.frame(in: .named(RowDragLook.space))])
                            })
                            .gesture(dragGesture(row.id, group.rows.map(\.id)))
                    }
                }
            }
            .padding(.bottom, 8)
            .coordinateSpace(name: RowDragLook.space)
            .onPreferenceChange(RowFrames.self) { found in
                if drag == nil {
                    frames = found
                    state.rowFramesForCheck = found
                }
            }
            .overlay(alignment: .topLeading) { copy }
        }
        .background(Theme.background)
        .limitTint(state.limitStep)
    }

    // ---- moving a session in its folder (D-400, D-401), the twin of RowDrag.cs ----

    /// After 6 points a copy of the row lifts off and follows the pointer; the row stays as a pale
    /// place that moves through its folder, and the other rows slide out of its way.
    private func dragGesture(_ id: String, _ ids: [String]) -> some Gesture {
        DragGesture(minimumDistance: RowDragLook.start, coordinateSpace: .named(RowDragLook.space))
            .onChanged { change in
                guard !landing, drag == nil || drag?.id == id else { return }
                if drag == nil { state.dragging = id }
                let to = place(id, ids, change.translation.height)
                withAnimation(Motion.reduceMotion ? nil : .easeOut(duration: RowDragLook.slide)) {
                    drag = (id, ids, change.translation, to)
                }
            }
            .onEnded { _ in
                guard let ended = drag, ended.id == id else { return }
                landing = true
                // The copy glides into the place, then the list takes the new order.
                withAnimation(Motion.reduceMotion ? nil : .easeOut(duration: RowDragLook.land)) {
                    drag = (ended.id, ended.ids, CGSize(width: 0, height: shift(ended.id)), ended.to)
                }
                DispatchQueue.main.asyncAfter(deadline: .now() + (Motion.reduceMotion ? 0 : RowDragLook.land)) {
                    let others = ended.ids.filter { $0 != ended.id }
                    let before = ended.to < others.count ? others[ended.to] : nil
                    drag = nil
                    landing = false
                    state.dragging = nil
                    if ended.ids.firstIndex(of: ended.id) != ended.to {
                        state.onMove?(ended.id, before)
                    } else {
                        state.onDragEnded?()
                    }
                }
            }
    }

    /// Where the dragged row would land among the other rows of its folder: before the first one
    /// whose middle is below the middle of the copy.
    private func place(_ id: String, _ ids: [String], _ moved: CGFloat) -> Int {
        guard let own = frames[id] else { return ids.firstIndex(of: id) ?? 0 }
        let middle = own.midY + moved
        let others = ids.filter { $0 != id }
        return others.firstIndex { (frames[$0]?.midY ?? .infinity) > middle } ?? others.count
    }

    /// How far a row of the dragged folder moves from where it stands: the new order is laid from
    /// the top of the folder down, row by row.
    private func shift(_ id: String) -> CGFloat {
        guard let drag, drag.ids.contains(id), let first = drag.ids.first.flatMap({ frames[$0] }) else { return 0 }
        var order = drag.ids.filter { $0 != drag.id }
        order.insert(drag.id, at: min(drag.to, order.count))
        var top = first.minY
        for each in order {
            guard let frame = frames[each] else { return 0 }
            if each == id { return top - frame.minY }
            top += frame.height
        }
        return 0
    }

    /// The copy that follows the pointer, tilted and with the shadow of cards.
    @ViewBuilder private var copy: some View {
        if let drag, let frame = frames[drag.id],
           let row = state.groups.flatMap(\.rows).first(where: { $0.id == drag.id }) {
            SessionRowView(row: row, chosen: false, state: state)
                .frame(width: frame.width)
                .background(Theme.raised)
                .rotationEffect(.degrees(landing ? 0 : RowDragLook.tilt))
                .shadow(color: .black.opacity(Theme.shadowOpacity), radius: Theme.shadowBlur / 2, y: Theme.shadowOffset)
                .offset(x: frame.minX, y: frame.minY + drag.moved.height)
                .allowsHitTesting(false)
        }
    }
}

/// The folder of a group, and under the mouse its three quiet buttons: a session of Claude Code and
/// a command line in this folder, with no question (D-350), and the folder in Finder (D-408).
private struct GroupHeader: View {
    let group: RowGroup
    @ObservedObject var state: TerminalState

    @State private var hovered = false
    @State private var gone = false

    var body: some View {
        HStack(spacing: 0) {
            GlitchName(
                text: group.name, size: Theme.textTiny, tone: LimitTint.folder(state.limitStep), glitches: state.glitches)
            Spacer(minLength: 4)
            // The buttons take no height: the name keeps the rhythm of the column (D-595).
            HStack(spacing: 0) {
                small(Strings.terminalGroupNewSession, { state.onNew?(group.folder, .claude) }) { Glyph("plus", .small) }
                small(Strings.terminalGroupNewShell, { state.onNew?(group.folder, .shell) }) { LineMark(data: BarMarks.prompt) }
                small(gone ? Strings.terminalFolderGone : Strings.terminalGroupOpenFolder, openFolder) { Glyph("folder-open", .small) }
            }
            .padding(.vertical, -6)
            .opacity(hovered ? 1 : 0)
        }
        .padding(EdgeInsets(top: 12, leading: Theme.pageGutter, bottom: 4, trailing: 12))
        .contentShape(Rectangle())
        .tip(group.folder)
        .onHoverFading { inside in
            hovered = inside
            if !inside { gone = false }
        }
        .lit(hovered)
    }

    /// A folder gone from the disk opens nothing: the tip says so at once, until the pointer leaves
    /// the button.
    private func openFolder() {
        gone = state.onOpenFolder?(group.folder) == false
        if gone {
            DispatchQueue.main.async { Tips.show(Strings.terminalFolderGone, at: NSEvent.mouseLocation, zoom: Tips.windowZoom) }
        }
    }

    private func small<Mark: View>(_ tip: String, _ action: @escaping () -> Void, @ViewBuilder mark: () -> Mark) -> some View {
        Button(action: action) {
            mark()
                .frame(width: Theme.actionRow, height: Theme.actionRow)
                .modifier(HoverLight())
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .tip(tip)
    }
}

/// One line of a row: the sign of its state in the column of signs, the name, and at the right the
/// time it waits for the person or sleeps (D-552, D-557). A row that asks to close is red, its
/// question stands in place of the time, and the hold of Space fills it from the left.
private struct SessionRowView: View {
    /// The room left of the column of signs, so the sign stands under the name of the folder, and
    /// the room right of the time.
    private static let left: CGFloat = 18
    private static let right: CGFloat = 16

    let row: SessionRow
    let chosen: Bool
    @ObservedObject var state: TerminalState

    @State private var hovered = false
    @State private var newName = ""
    @FocusState private var fieldFocused: Bool

    private var asking: Bool { state.closing == row.id }
    private var renaming: Bool { state.renaming == row.id }

    var body: some View {
        HStack(spacing: 0) {
            if let sign = SessionRows.sign(row) {
                SignMark(sign: sign, tone: asking ? Theme.destructive : nil)
            } else {
                Color.clear.frame(width: SignMark.columnWidth, height: 1)
            }
            if renaming { field } else { name }
        }
        .padding(EdgeInsets(top: 4, leading: Self.left, bottom: 5, trailing: renaming ? 1 : Self.right))
        .frame(height: 26)
        .lit(hovered && !asking)
        .background { if asking { HoldFill(hold: state.closeHold) } }
        .background(asking ? Theme.dangerAsk : chosen ? Theme.raised : Color.clear)
        .contentShape(Rectangle())
        .onHoverFading { hovered = $0 }
        .onTapGesture(count: 2) { state.onAskRename?(row.id) }
        .simultaneousGesture(TapGesture().onEnded { state.onChoose?(row.id) })
        // What the session did last, when the hook said it: the row has one line (D-557).
        .tip(row.line)
    }

    @ViewBuilder private var name: some View {
        let tone = asking ? Theme.destructive : chosen ? Theme.ink : SessionRows.quiet(row.state) ? Theme.quietText : Theme.muted
        // Near the end of a limit the names glitch (D-614); the chosen one keeps no broken letter.
        GlitchName(text: row.name, size: Theme.textBody, tone: tone, whole: chosen, glitches: state.glitches)
            .padding(.leading, 6)
        Spacer(minLength: 0)
        if !aside.isEmpty {
            Text(aside)
                .font(Theme.mono(Theme.textSmall))
                .foregroundStyle(asking ? Theme.destructive : Theme.quietText)
                .fixedSize()
                .padding(.leading, 10)
        }
    }

    private var aside: String {
        if asking { return SessionRows.closeQuestion(row.state) }
        return SessionRows.time(row, now: Int64(Date().timeIntervalSince1970)).map(SessionRows.timeText) ?? ""
    }

    /// The name as a field with all of it selected: Enter or leaving the field keeps the new name,
    /// Esc keeps the old one. The field takes the whole row: the time steps aside meanwhile.
    private var field: some View {
        TextField("", text: $newName)
            .textFieldStyle(.plain)
            .font(Theme.mono(Theme.textBody))
            .foregroundStyle(Theme.ink)
            .padding(.horizontal, 4)
            .padding(.vertical, 1)
            .hairlineFrame(Theme.muted)
            .padding(.leading, 2)
            .focused($fieldFocused)
            .onAppear {
                newName = row.name
                DispatchQueue.main.async { fieldFocused = true }
            }
            .onSubmit { state.onRenamed?(row.id, newName) }
            .onExitCommand { state.onRenamed?(row.id, nil) }
            .onChange(of: newName) { _, name in state.newName = name }
            .onChange(of: fieldFocused) { was, focused in
                if was, !focused, renaming { state.onRenamed?(row.id, newName) }
            }
    }
}

/// When a session was used last, in the words of the search.
enum SessionListWords {
    static func usedWords(_ lastUsed: Int64, _ now: Date) -> String {
        guard lastUsed > 0 else { return "" }
        let used = Date(timeIntervalSince1970: TimeInterval(lastUsed))
        let offset = TimeZone.current.secondsFromGMT(for: now) / 60
        let locale = Locale(identifier: Strings.language == .russian ? "ru_RU" : "en_US")
        let time = used.formatted(Date.FormatStyle(date: .omitted, time: .shortened).locale(locale))
        switch SessionRows.dayOf(lastUsed, Int64(now.timeIntervalSince1970), offsetMinutes: offset) {
        case .today:
            return time
        case .yesterday:
            return Strings.format(Strings.terminalYesterday, time)
        case .earlier:
            let format = Date.FormatStyle().day().month(.wide).locale(locale)
            return used.formatted(format)
        }
    }
}

/// The tilt of a dragged copy, the distance that starts a drag and the pale place it left, as in
/// Motion.cs: the same for the rows of sessions and the cards of the Office.
enum RowDragLook {
    static let start: CGFloat = 6
    static let tilt: Double = -2
    static let pale: Double = 0.3
    static let slide = Motion.screen
    static let land = Motion.screen
    static let space = "session rows"
}

/// Where each row stands, by its id.
struct RowFrames: PreferenceKey {
    static let defaultValue: [String: CGRect] = [:]

    static func reduce(value: inout [String: CGRect], nextValue: () -> [String: CGRect]) {
        value.merge(nextValue()) { _, new in new }
    }
}
