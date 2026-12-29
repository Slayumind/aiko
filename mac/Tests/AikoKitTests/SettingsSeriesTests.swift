import Foundation
import Testing

@testable import AikoKit

/// The settings in the language of the series (D-558): the chibi that changes its face, by the
/// rows of spec/cases/face-shuffle, and the pairs of the pages and their keys line. The twin of
/// SettingsSeriesTests.cs.
struct SettingsSeriesTests {
    private static var cases: JsonObject { SpecCases.json("face-shuffle") }

    private static func mood(_ name: String?) -> AikoMood? {
        AikoMood.allCases.first { String(describing: $0).lowercased() == name?.lowercased() }
    }

    @Test
    func theMoodsAreTheMoodsOfTheCases() {
        let moods = (Self.cases["moods"]?.arrayValue ?? []).map { Self.mood($0.stringValue) }
        #expect(moods == FaceShuffle.moods)
        #expect(Int((FaceShuffle.fade * 1000).rounded()) == Int(Self.cases["fadeMs"]?.int64Value ?? -1))
    }

    @Test
    func everyRollPicksTheMoodOfTheCases() {
        for row in Self.cases["next"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let now = Self.mood(parts[0].stringValue) ?? .angry
            let next = FaceShuffle.next(now, roll: parts[1].doubleValue ?? 0)
            #expect(next == Self.mood(parts[2].stringValue), "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func theFaceAlwaysChanges() {
        for mood in FaceShuffle.moods {
            for step in 0...20 {
                #expect(FaceShuffle.next(mood, roll: Double(step) * 0.05) != mood)
            }
        }
    }

    @Test
    func theKeysLineClosesTheSettingsOrAnswersTheQuestion() {
        let closed = SettingsKeys.line(asking: nil)
        #expect(closed.count == 1)
        #expect(closed.first?.key == "Esc")
        #expect(closed.first?.tone == .normal)

        let asking = SettingsKeys.line(asking: Strings.settingsKeyStartOver)
        #expect(asking.count == 2)
        #expect(asking[0].holds)
        #expect(asking[0].tone == .danger)
        #expect(asking[0].verb == Strings.settingsKeyStartOver)
        #expect(asking[1] == KeyPairs.cancel)
    }

    @Test
    func everythingThatDeletesOrResetsIsRed() {
        let red = [
            SettingsKeys.startOver, SettingsKeys.removeAiko, SettingsKeys.removeEnvironment, SettingsKeys.unbind,
            SettingsKeys.eraseMemory, SettingsKeys.model(downloading: false, ready: true), SettingsKeys.openAiKey(stored: true),
        ]
        #expect(red.allSatisfy { $0.tone == .danger })

        let plain = [
            SettingsKeys.quit, SettingsKeys.copyDiagnostics, SettingsKeys.addFolder, SettingsKeys.addFact,
            SettingsKeys.model(downloading: true, ready: false), SettingsKeys.model(downloading: false, ready: false),
            SettingsKeys.openAiKey(stored: false),
        ]
        #expect(plain.allSatisfy { $0.tone != .danger })
    }

    /// The owner, 24.12: K and M only save or download, a delete is Del as everywhere (D-660).
    @Test
    func theKeyAndTheModelOfTheVoiceGoWithDel() {
        #expect(SettingsKeys.model(downloading: false, ready: true).key == "Del")
        #expect(SettingsKeys.openAiKey(stored: true).key == "Del")

        #expect(SettingsKeys.model(downloading: false, ready: false).key == "M")
        #expect(SettingsKeys.model(downloading: true, ready: false).key == "M")
        #expect(SettingsKeys.openAiKey(stored: false).key == "K")
    }

    @Test(arguments: [
        (UpdateAction.check, KeyTone.normal), (.install, .ready), (.restart, .ready), (.openDownloadPage, .normal),
    ])
    func theUpdateKeyIsTheNextStep(action: UpdateAction, tone: KeyTone) {
        let pair = SettingsKeys.update(action, newer: "9.9.9")
        #expect(pair?.key == "U")
        #expect(pair?.tone == tone)
    }

    @Test
    func aBusyUpdateLineHasNoKey() {
        #expect(SettingsKeys.update(.none, newer: "9.9.9") == nil)
    }

    @Test
    func restoreAndResetStayClosedUntilTheyCanWork() {
        #expect(SettingsKeys.restore(picked: false).tone == .closed)
        #expect(SettingsKeys.restore(picked: true).tone == .normal)
        #expect(SettingsKeys.resetId(sending: false).tone == .closed)
        #expect(SettingsKeys.resetId(sending: true).tone == .normal)
    }

    @Test
    func aCaptionStartsWithACapital() {
        #expect(SettingsKeys.caption("start over") == "Start over")
    }
}
