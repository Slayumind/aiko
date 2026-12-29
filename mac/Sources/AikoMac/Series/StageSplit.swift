import AikoKit
import AppKit
import SwiftUI

/// The widths of the side panels (D-560), kept in terminal.json through the window. The twin of
/// PaneMemory.cs.
@MainActor
final class PaneMemory: ObservableObject {
    @Published private var widths: [Pane: Double] = [:]
    private let load: (Pane) -> Double?
    private let save: (Pane, Double) -> Void

    init(load: @escaping (Pane) -> Double? = { _ in nil }, save: @escaping (Pane, Double) -> Void = { _, _ in }) {
        self.load = load
        self.save = save
    }

    /// The width a panel shows in a window this wide.
    func shown(_ pane: Pane, window: CGFloat) -> CGFloat {
        PaneWidths.shown(pane, saved: widths[pane] ?? load(pane), window: window)
    }

    /// The width the owner left the panel at, before it is kept to a share of the window.
    func saved(_ pane: Pane) -> Double? { widths[pane] ?? load(pane) }

    func keep(_ pane: Pane, _ width: Double) {
        widths[pane] = width
        save(pane, width)
    }

    /// A double click on the line: back to the default width.
    func reset(_ pane: Pane) { keep(pane, PaneWidths.defaultWidth(pane)) }
}

/// The hairline between a picture and its side panel as a handle (D-560): a strip 7 wide over the
/// line, with the cursor of a width under the mouse. A drag gives the width the panel would have, a
/// double click asks for the default width. The twin of PaneDivider.cs.
struct PaneDivider: NSViewRepresentable {
    static let grip: CGFloat = 7

    let panelOnRight: Bool
    /// The width of the panel when a drag starts.
    let startWidth: () -> CGFloat
    /// The line moves: the width the panel would have now, and whether the line was let go.
    let dragged: (CGFloat, Bool) -> Void
    let reset: () -> Void

    @Environment(\.windowZoom) private var zoom

    func makeNSView(context: Context) -> PaneGrip { PaneGrip() }

    func updateNSView(_ view: PaneGrip, context: Context) {
        view.divider = self
        view.zoom = zoom
    }
}

/// The strip under the mouse. The drag is measured in the window, which does not move while the
/// line does.
final class PaneGrip: NSView {
    var divider: PaneDivider?
    var zoom: CGFloat = 1
    private var start: (x: CGFloat, width: CGFloat)?

    override func resetCursorRects() { addCursorRect(bounds, cursor: .resizeLeftRight) }

    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }

    override func mouseDown(with event: NSEvent) {
        if event.clickCount == 2 {
            divider?.reset()
            return
        }
        start = (event.locationInWindow.x, divider?.startWidth() ?? 0)
    }

    override func mouseDragged(with event: NSEvent) {
        if let width = width(event) { divider?.dragged(width, false) }
    }

    override func mouseUp(with event: NSEvent) {
        guard let width = width(event), let start else { return }
        self.start = nil
        // A press that did not move sets no width.
        if abs(event.locationInWindow.x - start.x) >= 1 { divider?.dragged(width, true) }
    }

    /// The panel grows as the line moves away from its side.
    private func width(_ event: NSEvent) -> CGFloat? {
        guard let start, let divider else { return nil }
        let moved = (event.locationInWindow.x - start.x) / zoom
        return start.width + (divider.panelOnRight ? -moved : moved)
    }
}

private struct WindowZoomKey: EnvironmentKey {
    static let defaultValue: CGFloat = 1
}

extension EnvironmentValues {
    /// The zoom of the window (D-384), for what is measured in the points of the window.
    var windowZoom: CGFloat {
        get { self[WindowZoomKey.self] }
        set { self[WindowZoomKey.self] = newValue }
    }
}

/// A screen of the series (DESIGN, «Экран — картинка и панель справа»): the picture on the left, a
/// hairline from top to bottom, and the panel on the right. A screen without a panel gives the
/// picture the whole width (D-572). The panel scrolls as a whole. Its line is a handle; let go far to
/// the right, the panel goes away as Esc takes it. The twin of StageSplit.cs.
struct StageSplit<Stage: View, Panel: View>: View {
    let pane: Pane
    @ObservedObject var memory: PaneMemory
    let shown: Bool
    /// A new panel starts from the top.
    var panelId: AnyHashable = 0
    let dismissed: () -> Void
    /// Whether the panel takes the whole width of a stage this wide, with the width it has saved: a
    /// selection in a narrow window (DashSelection.panelOnly). Esc, which clears the selection, brings
    /// the picture back.
    var panelOnly: (CGFloat, Double?) -> Bool = { _, _ in false }
    @ViewBuilder let stage: () -> Stage
    @ViewBuilder let panel: () -> Panel

    /// The width under the mouse while the line is dragged.
    @State private var dragging: PaneDrop?

    var body: some View {
        GeometryReader { box in
            let only = shown && panelOnly(box.size.width, memory.saved(pane))
            HStack(spacing: 0) {
                if only {
                    ScrollView { panel().frame(width: box.size.width, alignment: .topLeading) }.id(panelId)
                } else {
                    // A picture that needs more room than is left is cut at the line: it never pushes the
                    // panel out of the window.
                    stage().frame(minWidth: 0, maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading).clipped()
                    if shown {
                        side(window: box.size.width)
                            .transition(.move(edge: .trailing))
                    }
                }
            }
            .clipped()
            .animation(Motion.curve(Motion.standard, Motion.screen), value: shown)
        }
    }

    private func side(window: CGFloat) -> some View {
        let kept = memory.shown(pane, window: window)
        let width = dragging.map { CGFloat($0.width) } ?? kept
        return ScrollView {
            panel().frame(width: dragging?.folded == true ? kept : width, alignment: .topLeading)
        }
        .id(panelId)
        .frame(width: width, alignment: .leading)
        .clipped()
        .overlay(alignment: .leading) { Rule(down: true) }
        .overlay(alignment: .leading) {
            PaneDivider(panelOnRight: true, startWidth: { kept }, dragged: { to, dropped in
                drag(to, dropped, window)
            }, reset: { memory.reset(pane) })
                .frame(width: PaneDivider.grip)
                .offset(x: -(PaneDivider.grip / 2).rounded(.down))
        }
    }

    private func drag(_ width: CGFloat, _ dropped: Bool, _ window: CGFloat) {
        let drop = PaneWidths.dropped(width, window: window)
        guard dropped else {
            dragging = drop
            return
        }

        dragging = nil
        if drop.folded {
            dismissed()
        } else {
            memory.keep(pane, drop.width)
        }
    }
}
