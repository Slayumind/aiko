import Foundation

/// The letters of an environment where its name does not fit: beside its ring on the open island
/// (D-421), where two rings with only numbers did not say which account is which, and on its tab
/// in the narrowest window (D-535). The twin of EnvironmentInitial.cs.
public enum EnvironmentInitial {
    /// At most this many letters in the narrowest tab.
    private static let mostLetters = 3

    /// The first letter or digit of the name, in capitals; a name without one gets none.
    public static func of(_ name: String) -> String {
        guard let first = name.first(where: { $0.isLetter || $0.isNumber }) else {
            return ""
        }

        return String(first).uppercased()
    }

    /// The first letter or digit of each word of the name, in capitals, at most three: "Work ·
    /// Kodiaks" is "WK".
    public static func letters(_ name: String) -> String {
        var letters = ""
        var inWord = false
        var count = 0
        for letter in name {
            let part = letter.isLetter || letter.isNumber
            if part && !inWord && count < mostLetters {
                letters += String(letter).uppercased()
                count += 1
            }

            inWord = part
        }

        return letters
    }
}
