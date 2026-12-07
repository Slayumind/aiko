import Foundation
import Testing

@testable import AikoKit

/// Where a tool call of the Office works (D-563), by the rows of spec/cases/office-route. The twin
/// of OfficeRouteTests.cs.
struct OfficeRouteTests {
    private static var cases: JsonObject { SpecCases.json("office-route") }

    private static var environments: [OfficeRouteEnvironment] {
        (cases["environments"]?.arrayValue ?? []).map { environment in
            OfficeRouteEnvironment(
                environment["name"]?.stringValue ?? "",
                (environment["decks"]?.arrayValue ?? []).compactMap(\.stringValue))
        }
    }

    @Test
    func everyCallWorksInTheEnvironmentOfTheCases() {
        let here = Self.cases["here"]?.stringValue ?? ""
        for row in Self.cases["target"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            let target = OfficeRoute.target(parts[0].stringValue, parts[1].objectValue, Self.environments, here: here)
            #expect(target == parts[2].stringValue, "\(row.toJsonString(escaping: .relaxed)): \(target)")
        }
    }

    @Test
    func onlyTheCallsOfTheCasesAnswerFromEveryEnvironment() {
        for row in Self.cases["spans"]?.arrayValue ?? [] {
            let parts = row.arrayValue ?? []
            #expect(OfficeRoute.spans(parts[0].stringValue, parts[1].objectValue) == parts[2].boolValue, "\(row.toJsonString(escaping: .relaxed))")
        }
    }

    @Test
    func theAnswersOfEveryEnvironmentJoinUnderTheirNames() {
        let joined = Self.cases["joined"]?.objectValue
        let answers = (joined?["answers"]?.arrayValue ?? []).map { answer in
            let parts = answer.arrayValue ?? []
            return (environment: parts[0].stringValue ?? "", text: parts[1].stringValue ?? "", isError: parts[2].boolValue == true)
        }
        let result = OfficeRoute.join(answers)
        #expect(result.text == joined?["text"]?.stringValue)
        #expect(result.isError == joined?["isError"]?.boolValue)
    }

    @Test
    func everyToolButThoseOfTheSessionMayNameItsEnvironment() {
        for tool in OfficeToolList.all {
            let named = tool.properties.contains { $0.name == OfficeRoute.environmentArgument }
            #expect(named == !OfficeRoute.local.contains(tool.name), "\(tool.name)")
        }
    }
}
