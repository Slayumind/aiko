import Foundation

/// How much of a tab of the title bar fits (D-535).
public enum TitleTabForm: String, Sendable {
    /// The whole name of an environment; the sections of the Office in words.
    case full = "Full"
    /// The part of the name before " · "; the sections as icons.
    case short = "Short"
    /// The first letters of the words of the name; the sections as icons.
    case letters = "Letters"
}

/// The sections of the Office in the title bar (D-549): the plan of the days and months, the
/// register of decks, the dashboard of what was done. The twin of TitleSection in TitleTabs.cs.
public enum TitleSection: String, Sendable, CaseIterable {
    case plan = "Plan"
    case decks = "Decks"
    case dashboard = "Dashboard"
}

/// The tabs of the title bar: the environments, a line, the sections of the Office. They shrink
/// with the window; the limit and the counts of sessions never do. Rows: spec/cases/title-tabs. The
/// twin of TitleTabs.cs.
public enum TitleTabs {
    /// From this width the names are whole and the sections are words.
    public static let fullFrom = 1000.0

    /// From this width an environment shows the first part of its name.
    public static let shortFrom = 600.0

    private static let partMark = " · "

    /// The sections in the order of the row, each with the icon of the set it shows.
    public static let sections: [(section: TitleSection, icon: String)] = [
        (.plan, "play"),
        (.decks, "cards-blank"),
        (.dashboard, "poll-vertical"),
    ]

    public static func form(for width: Double) -> TitleTabForm {
        width >= fullFrom ? .full : width >= shortFrom ? .short : .letters
    }

    /// The sections of the Office show their words only in the widest form.
    public static func sectionWords(_ form: TitleTabForm) -> Bool {
        form == .full
    }

    /// What the tab of an environment shows of its name. The whole name stays in the tip.
    public static func label(_ name: String, _ form: TitleTabForm) -> String {
        switch form {
        case .full: name
        case .short: firstPart(name)
        case .letters: EnvironmentInitial.letters(name)
        }
    }

    private static func firstPart(_ name: String) -> String {
        let part = name.range(of: partMark).map { String(name[..<$0.lowerBound]) } ?? name
        return part.trimmingCharacters(in: .whitespaces)
    }
}
