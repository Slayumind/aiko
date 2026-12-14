import AikoKit
import AppKit
import SwiftUI

/// Words of a card with the names in them that lead somewhere (D-644): a name is ink among the words,
/// its tip says what it is, and a click opens it. A click beside a name does what the line does. The
/// twin of DocumentParts.Linked.
struct LinkedText: View {
    let pieces: [TextPiece]
    var tone = Theme.muted
    /// What a click beside a name does: ticks the line, or puts the caret into the field.
    var otherwise: (() -> Void)?
    let open: (CardLink) -> Void

    /// For --try-office: where the words of each text stand in the window, kept only while it runs.
    static var shownForCheck: [String: CGRect]?

    @State private var places = LinkPlaces()
    @State private var width: CGFloat = 0
    @State private var hovered: Int?
    @State private var id = UUID()

    @Environment(\.hoverLit) private var lit

    var body: some View {
        if pieces.contains(where: { $0.link != nil }) {
            words
                .frame(maxWidth: .infinity, alignment: .leading)
                .contentShape(Rectangle())
                .onGeometryChange(for: CGFloat.self, of: \.size.width) { width = $0 }
                .onGeometryChange(for: CGRect.self, of: { $0.frame(in: .global) }) { frame in
                    if Self.shownForCheck != nil { Self.shownForCheck?[pieces.map(\.text).joined()] = frame }
                }
                .onContinuousHover(coordinateSpace: .local) { phase in
                    if case .active(let point) = phase { hover(at(point)) } else { hover(nil) }
                }
                .onTapGesture(coordinateSpace: .local) { point in
                    if let link = at(point).flatMap({ pieces[$0].link }) { open(link) } else { otherwise?() }
                }
                .onDisappear { hover(nil) }
        } else if let otherwise {
            SmallText(pieces.map(\.text).joined(), tone).contentShape(Rectangle()).onTapGesture(perform: otherwise)
        } else {
            SmallText(pieces.map(\.text).joined(), tone)
        }
    }

    private var words: some View {
        let plain = lit ? Lit.step(tone) ?? tone : tone
        let text = pieces.enumerated().reduce(Text(verbatim: "")) { text, piece in
            text + Text(verbatim: piece.element.text)
                .foregroundColor(piece.element.link == nil ? plain : piece.offset == hovered ? Theme.positive : Theme.ink)
        }
        return WrappedText(text, size: Theme.textSmall)
            .animation(Motion.curve(Motion.standard, Motion.hover), value: hovered)
    }

    private func at(_ point: CGPoint) -> Int? { places.at(point, pieces, width: width) }

    private func hover(_ name: Int?) {
        guard name != hovered else { return }
        hovered = name
        Tips.leave(owner: id)
        (name == nil ? NSCursor.arrow : NSCursor.pointingHand).set()
        if let link = name.flatMap({ pieces.indices.contains($0) ? pieces[$0].link : nil }) {
            Tips.hover(link.title, owner: id, zoom: Tips.windowZoom)
        }
    }
}

/// Where the names stand in the words as they are wrapped at a width: the text laid out once more the
/// way WrappedText draws it.
@MainActor
final class LinkPlaces {
    private var pieces: [TextPiece] = []
    private var width: CGFloat = -1
    private var rects: [(piece: Int, rect: CGRect)] = []

    /// The height of the words, for the check that they wrap as SwiftUI wraps them.
    private(set) var height: CGFloat = 0

    func at(_ point: CGPoint, _ pieces: [TextPiece], width: CGFloat) -> Int? {
        lay(pieces, width)
        return rects.first { $0.rect.contains(point) }?.piece
    }

    /// The middle of the first place of a name, for the check that clicks it.
    func middle(of piece: Int, _ pieces: [TextPiece], width: CGFloat) -> CGPoint? {
        lay(pieces, width)
        return rects.first { $0.piece == piece }.map { CGPoint(x: $0.rect.midX, y: $0.rect.midY) }
    }

    private func lay(_ pieces: [TextPiece], _ width: CGFloat) {
        guard pieces != self.pieces || width != self.width else { return }
        self.pieces = pieces
        self.width = width
        rects = []
        let extra = WrappedText.extra(Theme.textSmall)
        let style = NSMutableParagraphStyle()
        style.lineSpacing = extra
        let storage = NSTextStorage(string: pieces.map(\.text).joined(), attributes: [.font: Theme.monoFont(Theme.textSmall), .paragraphStyle: style])
        let layout = NSLayoutManager()
        let room = NSTextContainer(size: CGSize(width: width, height: .greatestFiniteMagnitude))
        room.lineFragmentPadding = 0
        layout.addTextContainer(room)
        storage.addLayoutManager(layout)
        layout.ensureLayout(for: room)
        height = layout.usedRect(for: room).height + extra

        var start = 0
        for (index, piece) in pieces.enumerated() {
            let range = NSRange(location: start, length: (piece.text as NSString).length)
            start += range.length
            guard piece.link != nil else { continue }
            let glyphs = layout.glyphRange(forCharacterRange: range, actualCharacterRange: nil)
            layout.enumerateEnclosingRects(forGlyphRange: glyphs, withinSelectedGlyphRange: NSRange(location: NSNotFound, length: 0), in: room) { rect, _ in
                self.rects.append((index, rect.offsetBy(dx: 0, dy: extra / 2)))
            }
        }
    }
}

/// A field whose words lead somewhere (D-644). While nobody types in it, the same words with their
/// links stand over it; a click beside a link gives the field the keys, and it shows itself again. The
/// twin of LinkedField.cs.
struct LinkedField: View {
    let saved: String
    let placeholder: String
    let pieces: [TextPiece]
    let open: (CardLink) -> Void
    let save: (String) -> Void

    @State private var typing = false
    @State private var asked = 0

    private var covered: Bool { !typing && pieces.contains { $0.link != nil } }

    var body: some View {
        ZStack(alignment: .topLeading) {
            BareField(
                saved: saved, tone: Theme.muted, placeholder: placeholder, emptyAllowed: true, asked: asked,
                typing: { typing = $0 }, save: save
            )
            .opacity(covered ? 0 : 1)
            if covered { LinkedText(pieces: pieces, otherwise: { asked += 1 }, open: open) }
        }
    }
}
