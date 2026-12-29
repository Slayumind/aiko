import Foundation
import Testing

@testable import AikoKit

/// The faces are made by the design system and come as tools/faces.json (D-669). tools/faces.py writes
/// them into both cores, and these tests find a core that is behind the list. The twin of
/// FaceArtTests.cs.
struct FaceArtTests {
    private static let list: JsonObject = {
        let path = SpecCases.repository().appendingPathComponent("tools").appendingPathComponent("faces.json").path
        let text = (try? String(contentsOfFile: path, encoding: .utf8)) ?? ""
        return JsonNode.parse(text)?["faces"]?.objectValue ?? JsonObject()
    }()

    static let sizes = [16.0, 32, 33]

    @Test(arguments: FaceArtTests.sizes)
    func everyMoodIsDrawnAsTheDesignSystemDrewIt(points: Double) throws {
        let moods = try #require(Self.list["moods"]?.objectValue)
        #expect(moods.keys.sorted() == AikoMood.allCases.map { "\($0)" }.sorted())
        for mood in AikoMood.allCases {
            let picture = FaceArt.draw(mood, points: points)
            #expect(picture.head == Self.head(points))
            #expect(picture.features == Self.features("\(mood)", nil, points), "\(mood)")
            #expect(picture.frame == Self.frame(Self.size(points)))
        }
    }

    @Test(arguments: FaceArtTests.sizes)
    func everyStateWearsItsMoodAndItsSign(points: Double) throws {
        let states = try #require(Self.list["states"]?.objectValue)
        #expect(states.keys.map { $0.lowercased() }.sorted() == AikoFace.allCases.map { "\($0)" }.sorted())
        for face in AikoFace.allCases {
            let state = try #require(states["\(face)".capitalized])
            let mood = try #require(state["mood"]?.stringValue)
            let picture = FaceArt.draw(face, points: points)
            #expect(picture.head == Self.head(points))
            #expect(picture.features == Self.features(mood, state["sign"]?.stringValue, points), "\(face)")
        }
    }

    /// The icon of the app and the picture that takes its place in the Dock have one square.
    @Test
    func theDockHasTheSquareOfTheIconOfTheAppInEverySize() {
        for points in [16.0, 32, 64, 128] {
            #expect(FaceArt.icon(.tired, points: points).frame == Self.frame("iconOfMac"))
        }
    }

    private static func size(_ points: Double) -> String {
        points <= (list["smallUpTo"]?.doubleValue ?? 0) ? "small" : "large"
    }

    private static func frame(_ name: String) -> FaceFrame? {
        let view = list["view"]?[name]?.arrayValue?.compactMap(\.doubleValue) ?? []
        return view.count == 3 ? FaceFrame(left: view[0], top: view[1], size: view[2]) : nil
    }

    private static func head(_ points: Double) -> FaceShape? {
        list["head"]?[size(points)].map(shape)
    }

    /// The features of the mood, and the sign over them.
    private static func features(_ mood: String, _ sign: String?, _ points: Double) -> [FaceShape] {
        let marks = sign.flatMap { list["signs"]?[$0]?.arrayValue } ?? []
        return ((list["moods"]?[mood]?[size(points)]?.arrayValue ?? []) + marks).map(shape)
    }

    private static func shape(_ row: JsonNode) -> FaceShape {
        FaceShape(
            row["path"]?.stringValue ?? "", fill: row["fill"]?.stringValue, stroke: row["line"]?.stringValue,
            width: row["wide"]?.doubleValue ?? 0)
    }
}
