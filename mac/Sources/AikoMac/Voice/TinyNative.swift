import Foundation

/// The functions of libaiko_tinyasr.dylib, the face of tinyasr made for Aiko (native/tinyasr). The library
/// catches its own failures and returns them as an answer, so none of them can close the window. The twin
/// of TinyNative.cs.
struct TinyNative: @unchecked Sendable {
    /// The version of the functions this type was written for.
    private static let version: Int32 = 1

    /// The speech model and the model of silence; mac/Scripts/make-app.sh puts them there.
    static let folder = (Bundle.main.resourcePath ?? "") + "/tinyasr"

    /// Nil when the library is not there, does not load or is of another version.
    static let library: TinyNative? = load()

    typealias Version = @convention(c) () -> Int32
    typealias Open = @convention(c) (UnsafePointer<CChar>, UnsafePointer<CChar>, UnsafePointer<CChar>, UnsafePointer<CChar>) -> OpaquePointer?
    typealias Push = @convention(c) (OpaquePointer, UnsafePointer<Float>?, Int) -> Int32
    typealias Finish = @convention(c) (OpaquePointer) -> Int32
    typealias Text = @convention(c) (OpaquePointer, Int32, UnsafeMutablePointer<Int>) -> UnsafePointer<UInt8>?
    typealias Close = @convention(c) (OpaquePointer) -> Void

    let open: Open
    let push: Push
    let finish: Finish
    let text: Text
    let close: Close

    /// Opened by hand and not linked: a build of the app without the library still starts, and its
    /// settings say that the model does not.
    private static func load() -> TinyNative? {
        let file = (Bundle.main.privateFrameworksPath ?? "") + "/libaiko_tinyasr.dylib"
        guard FileManager.default.fileExists(atPath: file) else { return nil }
        guard let library = dlopen(file, RTLD_NOW | RTLD_LOCAL) else {
            Log.write("tinyasr did not load")
            return nil
        }

        func function<T>(_ name: String, _ type: T.Type) -> T? {
            dlsym(library, "aiko_speech_" + name).map { unsafeBitCast($0, to: type) }
        }
        guard let version = function("version", Version.self), version() == Self.version,
              let open = function("open", Open.self),
              let push = function("push", Push.self),
              let finish = function("finish", Finish.self),
              let text = function("text", Text.self),
              let close = function("close", Close.self) else {
            Log.write("tinyasr is of another version")
            return nil
        }
        return TinyNative(open: open, push: push, finish: finish, text: text, close: close)
    }
}
