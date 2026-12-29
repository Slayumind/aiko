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

    static let looks: [(FaceGround, Double)] = FaceGround.allCases.flatMap { ground in [16, 32, 33].map { (ground, $0) } }

    @Test(arguments: FaceArtTests.looks)
    func everyMoodIsDrawnAsTheDesignSystemDrewIt(look: (FaceGround, Double)) throws {
        let (ground, points) = look
        let moods = try #require(Self.list["moods"]?.objectValue)
        #expect(moods.keys.sorted() == AikoMood.allCases.map { "\($0)" }.sorted())
        for mood in AikoMood.allCases {
            let picture = FaceArt.draw(mood, ground, points: points)
            #expect(picture.shapes == Self.shapes("\(mood)", nil, ground, points), "\(mood)")
            #expect(picture.frame == Self.frame(points))
        }
    }

    @Test(arguments: FaceArtTests.looks)
    func everyStateWearsItsMoodAndItsSign(look: (FaceGround, Double)) throws {
        let (ground, points) = look
        let states = try #require(Self.list["states"]?.objectValue)
        #expect(states.keys.map { $0.lowercased() }.sorted() == AikoFace.allCases.map { "\($0)" }.sorted())
        for face in AikoFace.allCases {
            let state = try #require(states["\(face)".capitalized])
            let mood = try #require(state["mood"]?.stringValue)
            let wanted = Self.shapes(mood, state["sign"]?.stringValue, ground, points)
            #expect(FaceArt.draw(face, ground, points: points).shapes == wanted, "\(face)")
        }
    }

    private static func size(_ points: Double) -> String {
        points <= (list["smallUpTo"]?.doubleValue ?? 0) ? "small" : "large"
    }

    private static func frame(_ points: Double) -> FaceFrame? {
        let view = list["view"]?[size(points)]?.arrayValue?.compactMap(\.doubleValue) ?? []
        return view.count == 3 ? FaceFrame(left: view[0], top: view[1], size: view[2]) : nil
    }

    /// The head, the features of the mood, and the sign over them.
    private static func shapes(_ mood: String, _ sign: String?, _ ground: FaceGround, _ points: Double) -> [FaceShape] {
        var rows = [list["head"]?[size(points)]?["\(ground)"]].compactMap { $0 }
        rows += list["moods"]?[mood]?[size(points)]?.arrayValue ?? []
        if let sign {
            rows += list["signs"]?[sign]?["\(ground)"]?.arrayValue ?? []
        }
        return rows.map {
            FaceShape(
                $0["path"]?.stringValue ?? "", fill: $0["fill"]?.stringValue, stroke: $0["line"]?.stringValue,
                width: $0["wide"]?.doubleValue ?? 0)
        }
    }
}
