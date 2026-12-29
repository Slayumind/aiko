/// A colour of the palette as plain numbers, the way tools/tokens.py writes it into Theme.swift.
struct Rgba: Equatable {
    let red: Int
    let green: Int
    let blue: Int
    let alpha: Double

    init(_ red: Int, _ green: Int, _ blue: Int, alpha: Double = 1) {
        self.red = red
        self.green = green
        self.blue = blue
        self.alpha = alpha
    }
}
