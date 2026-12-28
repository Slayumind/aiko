import AikoKit
import AppKit
import SwiftUI

/// One face as a picture, for the settings. The twin of what FaceDrawing.For hands a WPF
/// Image on Windows.
///
/// The island and the menu bar icon draw their faces straight into a view, because they animate
/// them. A face in the window never moves, so a picture is enough.
enum FaceImage {
    static func make(_ picture: FacePicture, size: CGFloat) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: false) { box in
            FacePaint.drawUpwards(picture, in: box)
            return true
        }
    }
}

/// The picture inside SwiftUI, where the rest of the page lives: a state of the app or a mood.
struct FaceView: View {
    let picture: FacePicture
    let size: CGFloat

    init(face: AikoFace, size: CGFloat) {
        picture = FaceArt.draw(face, .dark, points: size)
        self.size = size
    }

    init(mood: AikoMood, size: CGFloat) {
        picture = FaceArt.draw(mood, .dark, points: size)
        self.size = size
    }

    var body: some View {
        Image(nsImage: FaceImage.make(picture, size: size))
            .resizable()
            .frame(width: size, height: size)
    }
}
