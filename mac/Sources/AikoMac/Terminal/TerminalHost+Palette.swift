import AikoKit
import AppKit
import SwiftUI

/// The palette of the window, the twin of TerminalHost.Palette.cs: the quick pick of a folder for a
/// new session (D-353). The conversations are found by the search of the Office (D-557).
extension TerminalHost {
    /// The id of the last line of the folder pick, which asks for any other folder.
    private static let otherFolder = "\u{1}other"

    /// "New session": the folders the sessions of this environment ran in, the latest first, and
    /// any other folder at the end. Enter starts Claude Code there, Cmd+Enter a command line.
    func pickFolderQuickly() {
        let environment = model.environment
        let palette = PaletteState(hint: Strings.terminalPickFolderHint, keys: Strings.terminalPickFolderKeys) { [weak self] query in
            guard let self else { return [] }
            let folders = FolderPick.find(self.sessions, environment: environment, query: query)
                .map { PaletteRow(id: $0.folder, name: $0.name, meta: $0.parent) }
            let other = PaletteRow(id: Self.otherFolder, name: [TextPart(Strings.terminalPickOtherFolder, false)],
                                   meta: "", quiet: true)
            return [PaletteGroup(title: "", rows: folders), PaletteGroup(title: "", rows: [other])]
        }
        palette.onPicked = { [weak self] folder, command in
            guard let self else { return }
            self.closePalette()
            let kind: SessionKind = command ? .shell : .claude
            if folder != Self.otherFolder {
                self.start(in: folder, kind: kind)
            } else if let picked = self.chooseFolder() {
                self.start(in: picked, kind: kind)
            }
        }
        showPalette(palette)
    }

    // ---- the palette over the window ----

    /// The palette at the top of the window, in the middle, over the terminal. A click anywhere
    /// else closes it, as Esc does.
    func showPalette(_ palette: PaletteState) {
        guard let window, let root = window.contentView else { return }
        closePalette()
        palette.onClosed = { [weak self] in self?.closePalette() }

        let cover = zoomed(PaletteCover(palette: palette, close: { [weak self] in self?.closePalette() }))
        cover.translatesAutoresizingMaskIntoConstraints = false
        root.addSubview(cover)
        NSLayoutConstraint.activate([
            cover.leadingAnchor.constraint(equalTo: root.leadingAnchor),
            cover.trailingAnchor.constraint(equalTo: root.trailingAnchor),
            cover.topAnchor.constraint(equalTo: root.topAnchor),
            cover.bottomAnchor.constraint(equalTo: root.bottomAnchor),
        ])
        paletteCover = cover
        window.makeFirstResponder(cover.host)
    }

    func closePalette() {
        guard let cover = paletteCover else { return }
        cover.removeFromSuperview()
        paletteCover = nil
        draw()
    }

    var paletteOpen: Bool { paletteCover != nil }
}

/// The room of the palette: the card under the title bar, in the middle, and the rest of the window
/// takes the click that closes it.
private struct PaletteCover: View {
    @ObservedObject var palette: PaletteState
    let close: () -> Void

    var body: some View {
        GeometryReader { room in
            ZStack(alignment: .top) {
                Color.black.opacity(0.001)
                    .onTapGesture(perform: close)
                PaletteView(state: palette)
                    .frame(width: max(240, min(PaletteView.cardWidth, room.size.width - 32)))
                    .padding(.top, TitleBarView.height + 8)
                    .transition(.opacity.combined(with: .scale(scale: 0.98, anchor: .top)))
            }
        }
    }
}
