import AikoKit
import AppKit
import SwiftUI

/// The part of --try-office for Focus, the Roadmap, the archive and the release line at the
/// terminal, the twin of --snapshot-office Focus|Roadmap|Archive and --snapshot-terminal
/// frame-release|frame-card on Windows. It shows a copy of an Office folder only: the folders of the
/// other environments are AIKO_TRY_OTHER_OFFICE or none.
///
/// What: focus and roadmap (AIKO_TRY_DRAG=<number>,<dx>,<dy> holds a row in the air; AIKO_TRY_FILTER
/// keeps one deck of the roadmap), archive (AIKO_TRY_SEARCH, AIKO_TRY_ASK=<card> opens the delete
/// question), timing (the archive opened and scrolled, with the times in the log), and line (the
/// frame of the terminal with the line of the sessions try-release and try-card of the copy).
@MainActor
enum OfficeScreensCheck {
    static let shown: Set<String> = ["focus", "roadmap", "archive", "timing", "line"]

    /// The copy alone: the count of both environments reads only the folder the check names.
    static func prepare(_ variables: [String: String]) {
        let other = variables["AIKO_TRY_OTHER_OFFICE"]
        OfficeFocusModel.otherOffices = { _ in other.map { [$0] } ?? [] }
    }

    static func show(_ host: TerminalHost, _ what: String, _ variables: [String: String]) async {
        switch what {
        case "focus":
            host.openOffice(at: OfficePlace(.focus))
            await hold(host, variables)
        case "roadmap":
            host.openOffice(at: OfficePlace(.roadmap))
            if case .roadmap(let model) = host.office?.screen {
                model.deck = variables["AIKO_TRY_FILTER"]
            }
            await hold(host, variables)
        case "archive":
            host.openOffice(at: OfficePlace(.archive))
            if case .archive(let model) = host.office?.screen {
                model.search = variables["AIKO_TRY_SEARCH"] ?? ""
                let asked = variables["AIKO_TRY_ASK"].flatMap(Int.init)
                model.asked = host.office?.store.book.archive.cards.first { $0.number == asked }
            }
        case "timing":
            timing(host)
        default:
            LineWindow.show(over: host.window, folder: host.officeFolderForCheck ?? "")
        }
    }

    /// A row of Focus or the Roadmap held in the air for a picture.
    private static func hold(_ host: TerminalHost, _ variables: [String: String]) async {
        try? await Task.sleep(for: .seconds(1))
        guard let held = variables["AIKO_TRY_DRAG"]?.split(separator: ",").compactMap({ Double($0) }), held.count == 3,
              let (drag, lines) = columns(host) else { return }
        let holding = drag.holdForCheck(Int(held[0]), by: CGSize(width: held[1], height: held[2]), lines: lines)
        Log.write("self test: office holds row \(Int(held[0])): \(holding)")
    }

    private static func columns(_ host: TerminalHost) -> (ColumnDragModel, [[ColumnLine]])? {
        guard let office = host.office?.store.office else { return nil }
        switch host.office?.screen {
        case .focus(let model): return (model.drag, model.columnLines(office))
        case .roadmap(let model): return (model.drag, model.columnLines(office))
        default: return nil
        }
    }

    // ---- the archive of a year: how long it takes to open and to scroll ----

    private static func timing(_ host: TerminalHost) {
        host.openOffice()
        guard let window = host.window, let root = window.contentView else { return }
        let cards = host.office?.store.book.archive.cards.count ?? 0

        let opened = measure {
            host.office?.go(OfficePlace(.archive))
            root.layoutSubtreeIfNeeded()
            root.display()
        }
        Log.write("self test: office archive of \(cards) cards opens in \(milliseconds(opened)) ms")

        guard let scroll = largestScroll(in: root), let document = scroll.documentView else {
            Log.write("self test: office archive FAIL no list to scroll")
            return
        }

        // As a wheel scrolls, a row a step down 200 rows; then two screens a step, to the end of
        // the table and back. Each step is drawn.
        let clip = scroll.contentView
        let most = max(0, document.frame.height - clip.bounds.height)
        func step(to y: CGFloat) -> Double {
            measure {
                clip.scroll(to: NSPoint(x: 0, y: document.isFlipped ? y : most - y))
                scroll.reflectScrolledClipView(clip)
                root.layoutSubtreeIfNeeded()
                root.display()
            }
        }

        report("a row", (1...200).map { step(to: min(CGFloat($0) * 36, most)) })
        var jumps: [Double] = []
        var y: CGFloat = 0
        for down in [true, false] {
            while down ? y < most : y > 0 {
                y = min(max(y + (down ? 1 : -1) * clip.bounds.height * 2, 0), most)
                jumps.append(step(to: y))
            }
        }
        report("two screens", jumps)
        Log.write("self test: office archive list height \(Int(document.frame.height))")
    }

    private static func report(_ what: String, _ steps: [Double]) {
        let sorted = steps.sorted()
        Log.write("self test: office archive scrolled \(what) a step, \(steps.count) steps, "
            + "median \(milliseconds(sorted[sorted.count / 2])) ms, slowest \(milliseconds(sorted.last ?? 0)) ms")
    }

    private static func measure(_ work: () -> Void) -> Double {
        let start = DispatchTime.now().uptimeNanoseconds
        work()
        return Double(DispatchTime.now().uptimeNanoseconds - start) / 1_000_000
    }

    private static func milliseconds(_ value: Double) -> String {
        String(format: "%.1f", value)
    }

    private static func largestScroll(in view: NSView) -> NSScrollView? {
        var best: NSScrollView?
        func walk(_ view: NSView) {
            if let scroll = view as? NSScrollView, let height = scroll.documentView?.frame.height,
               height > (best?.documentView?.frame.height ?? 0) {
                best = scroll
            }
            view.subviews.forEach(walk)
        }
        walk(view)
        return best
    }

    // ---- the run with the mouse ----

    /// Drags on Focus and the Roadmap with real events, restores and deletes in the archive, and
    /// links a new session; the copy changes.
    static func withTheMouse(_ host: TerminalHost, folder: String) async {
        host.openOffice(at: OfficePlace(.focus))
        try? await Task.sleep(for: .seconds(1))
        check("the copy of today was made when the Office was read",
              host.office.map { !$0.store.backups().isEmpty } ?? false)
        if let store = host.office?.store,
           let card = OfficeDay.list(store.office, .today).first(where: { $0.status != .done }),
           case .focus(let model) = host.office?.screen {
            let tomorrow = (model.drag.columns[1]?.midX ?? 0) - (model.drag.columns[0]?.midX ?? 0)
            await drag(host, model.drag, card.number, lines: { model.columnLines(store.office) }, by: CGSize(width: tomorrow, height: 0))
            check("a card dragged to Tomorrow lands there", store.office.findCard(card.number)?.focus?.list == .tomorrow)
        } else {
            check("the copy has a card to do today", false)
        }

        host.office?.go(OfficePlace(.roadmap))
        try? await Task.sleep(for: .seconds(1))
        if let store = host.office?.store, case .roadmap(let model) = host.office?.screen,
           let release = model.columns(store.office)[2].first {
            let left = (model.drag.columns[0]?.midX ?? 0) - (model.drag.columns[2]?.midX ?? 0)
            await drag(host, model.drag, release.number, lines: { model.columnLines(store.office) }, by: CGSize(width: left, height: 0))
            check("a release dragged to this month is planned for it",
                  store.office.findRelease(release.number).map { OfficeReleases.columnOf($0, OfficeStore.today) } == .thisMonth)
        } else {
            check("the copy has a release later", false)
        }

        host.office?.go(OfficePlace(.archive))
        try? await Task.sleep(for: .seconds(1))
        if let store = host.office?.store, case .archive(let model) = host.office?.screen,
           let first = store.book.archive.cards.first, let second = store.book.archive.cards.dropFirst().first {
            model.restore(first)
            check("a restored card is back in the Office", store.office.findCard(first.number) != nil)
            model.asked = second
            check("Esc closes the delete question first", host.office?.escape() == true && model.asked == nil
                && host.office?.place.page == .archive)
            model.delete(second)
            check("a deleted card is gone", !store.book.archive.cards.contains { $0.number == second.number })
        } else {
            check("the copy has two archived cards", false)
        }

        // A new session of a card: its line follows it. The folder of the session is not there, so
        // nothing starts.
        if let card = host.office?.store.office.cards.first(where: { $0.status != .done }) {
            let missing = (NSTemporaryDirectory() as NSString).appendingPathComponent("aiko-try-office-\(UUID().uuidString)")
            let session = host.startForCheck(in: missing, kind: .claude) ?? ""
            host.linkNewSession(session) { OfficeSessions.linkToCard($0, $1, card.number, OfficeStore.now) }
            check("a new session of a card has its line at the terminal", host.state.officeLine?.line.card == card.number
                || host.state.officeLine?.line.release == card.release)
            host.state.onOfficeLineUnlink?()
            try? await Task.sleep(for: .milliseconds(300))
            check("the cross unlinks the session", host.state.officeLine == nil)
        }
    }

    private static func drag(_ host: TerminalHost, _ drag: ColumnDragModel, _ id: Int, lines: () -> [[ColumnLine]], by: CGSize) async {
        guard let middle = drag.middle(of: id, lines: lines()), let height = host.window?.contentView?.bounds.height else { return }
        let start = NSPoint(x: drag.origin.x + middle.x, y: height - drag.origin.y - middle.y)
        send(host, .leftMouseDown, start)
        for step in 1...12 {
            try? await Task.sleep(for: .milliseconds(30))
            let part = CGFloat(step) / 12
            send(host, .leftMouseDragged, NSPoint(x: start.x + by.width * part, y: start.y - by.height * part))
        }
        try? await Task.sleep(for: .milliseconds(60))
        send(host, .leftMouseUp, NSPoint(x: start.x + by.width, y: start.y - by.height))
        try? await Task.sleep(for: .milliseconds(800))
    }

    private static func send(_ host: TerminalHost, _ type: NSEvent.EventType, _ point: NSPoint) {
        guard let window = host.window, let event = NSEvent.mouseEvent(
            with: type, location: point, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime,
            windowNumber: window.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1) else { return }
        window.sendEvent(event)
    }

    private static func check(_ what: String, _ ok: Bool) {
        Log.write("self test: office \(ok ? "ok" : "FAIL") \(what)")
    }
}

/// A window with the frame of the terminal twice, as --snapshot-terminal frame-release and
/// frame-card draw it: a session on a release and a session on a lone card, from the links of the
/// copy (try-release, try-card).
@MainActor
private enum LineWindow {
    static func show(over owner: NSWindow?, folder: String) {
        let office = (try? OfficeDisk.read(folder, OfficeStore.today))?.office ?? .empty
        let window = NSWindow(
            contentRect: NSRect(x: 0, y: 0, width: 900, height: 200),
            styleMask: [.titled, .closable, .fullSizeContentView], backing: .buffered, defer: false)
        window.isReleasedWhenClosed = false
        window.titlebarAppearsTransparent = true
        window.backgroundColor = Theme.nsBackground
        window.contentView = NSHostingView(rootView: VStack(spacing: 16) {
            ForEach(["try-release", "try-card"], id: \.self) { session in
                frame("Fix the scroll of the feed", OfficeSessions.line(office, session), office)
            }
        }
        .padding(EdgeInsets(top: 40, leading: 12, bottom: 12, trailing: 12))
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .top)
        .background(Theme.background))
        if let owner {
            window.setFrameOrigin(NSPoint(x: owner.frame.midX - 450, y: owner.frame.midY - 100))
        }
        window.makeKeyAndOrderFront(nil)
        for session in ["try-release", "try-card"] {
            Log.write("self test: office line of \(session): \(OfficeSessions.line(office, session).map { "\($0.name) \($0.done)/\($0.all)" } ?? "none")")
        }
    }

    private static func frame(_ name: String, _ line: SessionLine?, _ office: OfficeData) -> some View {
        TitledFrame(padding: EdgeInsets()) {
            Text(name).font(Theme.mono(Theme.textBody)).foregroundStyle(Theme.ink)
        } aside: {
            if let line {
                OfficeLineLabel(line: line, deck: office.findDeck(line.deck), open: {}, unlink: {})
            }
        } content: {
            Color.clear
        }
        .frame(height: 60)
    }
}
