import AikoKit
import AppKit

/// The self test door `--try-face-icon`: another face comes to the menu bar icon and the calm one comes
/// back. The app counts its own pictures, for a machine nobody is looking at. Windows hands the tray
/// eight pictures per step; this one has to draw many more than that, because it is smooth.
@MainActor
enum IconCheck {
    static func run(_ shell: AikoShell) {
        // The pictures themselves, not their hashes: Foundation hashes only a part of a large
        // value, and two icons a frame apart differ in very few bytes.
        var pictures: [Data] = []
        let timer = Timer(timeInterval: 0.02, repeats: true) { _ in
            MainActor.assumeIsolated {
                if let picture = shell.iconPictureForCheck {
                    pictures.append(picture)
                }
            }
        }

        RunLoop.main.add(timer, forMode: .common)
        shell.showFaceForCheck(.working)

        after(0.8) {
            Log.write("self test: face on the icon, \(Set(pictures).count) different pictures "
                + "in \(pictures.count) looks")
            pictures = []
            shell.showFaceForCheck(.fresh)
        }

        after(1.8) {
            timer.invalidate()
            Log.write("self test: the calm face is back, \(Set(pictures).count) different pictures "
                + "in \(pictures.count) looks")
            NSApp.terminate(nil)
        }
    }

    private static func after(_ seconds: Double, _ step: @escaping () -> Void) {
        DispatchQueue.main.asyncAfter(deadline: .now() + seconds) { step() }
    }
}
