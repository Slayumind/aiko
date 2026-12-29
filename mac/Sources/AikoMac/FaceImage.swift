import AikoKit
import AppKit
import SwiftUI

/// One face as a picture, for the window. The twin of what FaceDrawing.For hands a WPF Image on Windows.
///
/// The island and the icons draw their faces themselves, because they turn from one to another. A face on
/// a page never moves, so a picture is enough.
enum FaceImage {
    static func make(_ picture: FacePicture, size: CGFloat, head: Bool = true, features: Bool = true) -> NSImage {
        NSImage(size: NSSize(width: size, height: size), flipped: false) { box in
            FacePaint.upwards(in: box) {
                FacePaint.draw(picture, in: box, head: head, features: features)
            }
            return true
        }
    }
}

/// The picture inside SwiftUI, where the rest of the page lives.
struct FaceView: View {
    let mood: AikoMood
    let size: CGFloat

    var body: some View {
        Image(nsImage: FaceImage.make(FaceArt.draw(mood, points: size), size: size))
            .resizable()
            .frame(width: size, height: size)
    }
}

/// The face on the chip of the agents. The head stays, and the features of a new face come as the old ones
/// go, the way the icon does it (FaceBlend). Whoever shows it says how long that takes.
struct TurningFace: View {
    let face: AikoFace
    let size: CGFloat

    var body: some View {
        let picture = FaceArt.draw(face, points: size)
        ZStack {
            Image(nsImage: FaceImage.make(picture, size: size, features: false)).resizable()
            Image(nsImage: FaceImage.make(picture, size: size, head: false)).resizable().id(face).transition(.opacity)
        }
        .frame(width: size, height: size)
    }
}
