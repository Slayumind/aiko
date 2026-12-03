namespace Aiko.Core;

/// The letters of an environment where its name does not fit: beside its ring on the open island
/// (D-421), where two rings with only numbers did not say which account is which, and on its tab
/// in the narrowest window (D-535).
public static class EnvironmentInitial
{
    /// At most this many letters in the narrowest tab.
    private const int MostLetters = 3;

    /// The first letter or digit of the name, in capitals; a name without one gets none.
    public static string Of(string name)
    {
        foreach (var letter in name)
        {
            if (char.IsLetterOrDigit(letter))
            {
                return char.ToUpperInvariant(letter).ToString();
            }
        }

        return "";
    }

    /// The first letter or digit of each word of the name, in capitals, at most three: "Work ·
    /// Kodiaks" is "WK".
    public static string Letters(string name)
    {
        var letters = new System.Text.StringBuilder();
        var inWord = false;
        foreach (var letter in name)
        {
            var part = char.IsLetterOrDigit(letter);
            if (part && !inWord && letters.Length < MostLetters)
            {
                letters.Append(char.ToUpperInvariant(letter));
            }

            inWord = part;
        }

        return letters.ToString();
    }
}
