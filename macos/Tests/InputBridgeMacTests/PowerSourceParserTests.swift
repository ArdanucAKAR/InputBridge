import Foundation
import XCTest

// Descriptions as IOPSCopyPowerSourcesByType returned them on a Mac with a Magic Trackpad, AirPods Pro and a G915 TKL
// on Bluetooth LE (trimmed to the keys the parser reads, plus a few it must ignore).

private let trackpad: [String: Any] = [
    "Type": "Accessory Source", "Accessory Category": "Trackpad", "Accessory Identifier": "3C:50:02:BF:32:A8",
    "Name": "Ardanuc’s Magic Trackpad", "Current Capacity": 94, "Max Capacity": 100, "Is Charging": 0,
    "Is Present": 1, "Transport Type": "Bluetooth", "Vendor ID": 76,
]

private let g915: [String: Any] = [
    "Type": "Accessory Source", "Accessory Category": "Mouse", "Accessory Identifier": "7960FDF9-2E23-AB72-7C9F-1032E2D6D4E0",
    "Name": "G915 TKL", "Current Capacity": 80, "Max Capacity": 100, "Transport Type": "Bluetooth LE", "Vendor ID": 1133,
]

private func earbud(_ part: String, _ percent: Int, charging: Int = 0) -> [String: Any] {
    [
        "Type": "Accessory Source", "Accessory Category": "Headset", "Name": "AirPods Pro", "Part Identifier": part,
        "Group Identifier": "1748B0E2", "Current Capacity": percent, "Max Capacity": 100, "Is Charging": charging,
        "Is Present": 1,
    ]
}

private let airPodsCombined: [String: Any] = [
    "Type": "Accessory Source", "Accessory Category": "Headset", "Name": "AirPods Pro", "Part Identifier": "Combined",
    "Group Identifier": "1748B0E2", "Current Capacity": 75, "Max Capacity": 100, "Is Charging": 0, "Is Present": 1,
    "Combined Parts": [earbud("Left", 75), earbud("Right", 74)],
]

private let airPodsCase: [String: Any] = [
    "Type": "Accessory Source", "Accessory Category": "Audio Battery Case", "Name": "AirPods Pro Case",
    "Part Identifier": "Case", "Group Identifier": "1748B0E2", "Current Capacity": 96, "Max Capacity": 100,
    "Is Charging": 1, "Is Present": 1,
]

private let internalBattery: [String: Any] = [
    "Type": "InternalBattery", "Name": "InternalBattery-0", "Current Capacity": 50, "Max Capacity": 100,
    "Is Charging": 1, "Is Present": 1,
]

private let keyboardPattern = try! NSRegularExpression(pattern: "G915|G913", options: [.caseInsensitive])
private let now = Date(timeIntervalSince1970: 0)

private func parse(_ descriptions: [[String: Any]]) -> [BatteryReading] {
    PowerSourceParser.readings(descriptions, keyboardPattern: keyboardPattern, readAt: now)
}

final class PowerSourceParserTests: XCTestCase {
    func testTrackpad() {
        XCTAssertEqual(parse([trackpad]), [
            BatteryReading(
                deviceId: "bluetooth:3C:50:02:BF:32:A8", name: "Ardanuc’s Magic Trackpad", kind: .trackpad,
                components: [BatteryComponent(role: .main, percent: 94, charging: false)], readAt: now),
        ])
    }

    func testKeyboardMatchingThePatternIsTheSharedKeyboardWhateverItsCategory() {
        // macOS files the G915 under "Mouse".
        XCTAssertEqual(parse([g915]), [
            BatteryReading(
                deviceId: BatteryIds.sharedKeyboard, name: "G915 TKL", kind: .keyboard,
                components: [BatteryComponent(role: .main, percent: 80, charging: false)], readAt: now),
        ])
    }

    func testAirPodsCombinedPartsAndCaseMakeOneHeadset() {
        XCTAssertEqual(parse([airPodsCombined, airPodsCase]), [
            BatteryReading(
                deviceId: "apple:AirPods Pro", name: "AirPods Pro", kind: .headset,
                components: [
                    BatteryComponent(role: .left, percent: 75, charging: false),
                    BatteryComponent(role: .right, percent: 74, charging: false),
                    BatteryComponent(role: .case, percent: 96, charging: true),
                ],
                readAt: now),
        ])
    }

    func testCaseBeforeEarbudsStillGroupsUnderTheHeadsetName() {
        XCTAssertEqual(parse([airPodsCase, airPodsCombined]).map(\.name), ["AirPods Pro"])
        XCTAssertEqual(parse([airPodsCase, airPodsCombined]).first?.components.count, 3)
    }

    func testEarbudsListedOneByOne() {
        let readings = parse([earbud("Left", 40), earbud("Right", 30, charging: 1)])
        XCTAssertEqual(readings.first?.components, [
            BatteryComponent(role: .left, percent: 40, charging: false),
            BatteryComponent(role: .right, percent: 30, charging: true),
        ])
    }

    func testCaseAloneIsAHeadsetWithOnlyTheCase() {
        // Earbuds in the closed case report only the case.
        let readings = parse([airPodsCase])
        XCTAssertEqual(readings.map(\.name), ["AirPods Pro"])
        XCTAssertEqual(readings.first?.components, [BatteryComponent(role: .case, percent: 96, charging: true)])
    }

    func testSkipsTheMacsOwnBatteryAndAbsentOrLevellessSources() {
        var absent = trackpad
        absent["Is Present"] = 0
        var levelless = g915
        levelless["Current Capacity"] = nil
        XCTAssertEqual(parse([internalBattery, absent, levelless]), [])
    }

    func testPercentIsCurrentOverMaxClamped() {
        var mouse = trackpad
        mouse["Accessory Category"] = "Mouse"
        mouse["Current Capacity"] = 3
        mouse["Max Capacity"] = 4
        XCTAssertEqual(parse([mouse]).first?.components.first?.percent, 75)
        XCTAssertEqual(parse([mouse]).first?.kind, .mouse)
        mouse["Current Capacity"] = 9
        XCTAssertEqual(parse([mouse]).first?.components.first?.percent, 100)
    }

    func testDropsDevicesPairedButNotConnected() {
        // AirPods in their closed case stay in the power source list with their last levels.
        let readings = parse([trackpad, airPodsCombined, airPodsCase, g915])
        let shown = PowerSourceParser.connected(readings, pairedNames: [
            "AirPods Pro": false, "Ardanuc’s Magic Trackpad": true,
        ])
        XCTAssertEqual(shown.map(\.name), ["Ardanuc’s Magic Trackpad", "G915 TKL"])
    }

    func testKeepsANameThatIsAlsoConnected() {
        let readings = parse([airPodsCombined])
        // pairedNames is reduced to connected-wins before it gets here; a name that is connected anywhere stays.
        XCTAssertEqual(PowerSourceParser.connected(readings, pairedNames: ["AirPods Pro": true]).count, 1)
        // Not paired with this Mac's Bluetooth at all (e.g. a Bluetooth LE keyboard IOBluetooth does not list): kept.
        XCTAssertEqual(PowerSourceParser.connected(parse([g915]), pairedNames: [:]).count, 1)
    }

    func testPairedNamesConnectedWins() {
        XCTAssertEqual(
            PowerSourceParser.pairedNames([("AirPods Pro", false), ("AirPods Pro", true), ("Old Mouse", false)]),
            ["AirPods Pro": true, "Old Mouse": false])
    }
}
