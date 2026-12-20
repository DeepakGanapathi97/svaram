import Foundation

/// Canonical macOS Carbon/CG key codes, modifier ordering, and keycap labels for custom dictation shortcuts.
public enum HotkeyKeyCatalog {
    public static let capsLock: UInt16 = 57
    public static let helpInsert: UInt16 = 114
    public static let leftOption: UInt16 = 58
    public static let rightOption: UInt16 = 61
    public static let leftControl: UInt16 = 59
    public static let rightControl: UInt16 = 62
    public static let leftShift: UInt16 = 56
    public static let rightShift: UInt16 = 60
    public static let leftCommand: UInt16 = 55
    public static let rightCommand: UInt16 = 54
    public static let fnGlobe: UInt16 = 63

    public static let returnKey: UInt16 = 36
    public static let tab: UInt16 = 48
    public static let space: UInt16 = 49
    public static let delete: UInt16 = 51
    public static let escape: UInt16 = 53
    public static let forwardDelete: UInt16 = 117
    public static let home: UInt16 = 115
    public static let end: UInt16 = 119
    public static let pageUp: UInt16 = 116
    public static let pageDown: UInt16 = 121
    public static let leftArrow: UInt16 = 123
    public static let rightArrow: UInt16 = 124
    public static let downArrow: UInt16 = 125
    public static let upArrow: UInt16 = 126

    public static let f1: UInt16 = 122
    public static let f2: UInt16 = 120
    public static let f3: UInt16 = 99
    public static let f4: UInt16 = 118
    public static let f5: UInt16 = 96
    public static let f6: UInt16 = 97
    public static let f7: UInt16 = 98
    public static let f8: UInt16 = 100
    public static let f9: UInt16 = 101
    public static let f10: UInt16 = 109
    public static let f11: UInt16 = 103
    public static let f12: UInt16 = 111
    public static let f13: UInt16 = 105
    public static let f14: UInt16 = 107
    public static let f15: UInt16 = 113
    public static let f16: UInt16 = 106
    public static let f17: UInt16 = 64
    public static let f18: UInt16 = 79
    public static let f19: UInt16 = 80
    public static let f20: UInt16 = 90

    public static let keyA: UInt16 = 0
    public static let keyS: UInt16 = 1
    public static let keyD: UInt16 = 2
    public static let keyF: UInt16 = 3
    public static let keyH: UInt16 = 4
    public static let keyG: UInt16 = 5
    public static let keyZ: UInt16 = 6
    public static let keyX: UInt16 = 7
    public static let keyC: UInt16 = 8
    public static let keyV: UInt16 = 9
    public static let keyB: UInt16 = 11
    public static let keyQ: UInt16 = 12
    public static let keyW: UInt16 = 13
    public static let keyE: UInt16 = 14
    public static let keyR: UInt16 = 15
    public static let keyY: UInt16 = 16
    public static let keyT: UInt16 = 17
    public static let key1: UInt16 = 18
    public static let key2: UInt16 = 19
    public static let key3: UInt16 = 20
    public static let key4: UInt16 = 21
    public static let key6: UInt16 = 22
    public static let key5: UInt16 = 23
    public static let equals: UInt16 = 24
    public static let key9: UInt16 = 25
    public static let key7: UInt16 = 26
    public static let minus: UInt16 = 27
    public static let key8: UInt16 = 28
    public static let key0: UInt16 = 29
    public static let rightBracket: UInt16 = 30
    public static let keyO: UInt16 = 31
    public static let keyU: UInt16 = 32
    public static let leftBracket: UInt16 = 33
    public static let keyI: UInt16 = 34
    public static let keyP: UInt16 = 35
    public static let keyL: UInt16 = 37
    public static let keyJ: UInt16 = 38
    public static let quote: UInt16 = 39
    public static let keyK: UInt16 = 40
    public static let semicolon: UInt16 = 41
    public static let backslash: UInt16 = 42
    public static let comma: UInt16 = 43
    public static let slash: UInt16 = 44
    public static let keyN: UInt16 = 45
    public static let keyM: UInt16 = 46
    public static let period: UInt16 = 47
    public static let grave: UInt16 = 50

    private struct Descriptor: Sendable {
        let keyCap: String
        let displayName: String
        let compactBadge: String
        let isModifier: Bool
        let isSafeStandalone: Bool
        let sortOrder: Int
    }

    private static let descriptors: [UInt16: Descriptor] = [
        fnGlobe: Descriptor(keyCap: "Fn", displayName: "Fn / Globe", compactBadge: "Fn", isModifier: true, isSafeStandalone: true, sortOrder: 5),
        leftControl: Descriptor(keyCap: "⌃ Control", displayName: "Left Control", compactBadge: "⌃ Left", isModifier: true, isSafeStandalone: true, sortOrder: 10),
        rightControl: Descriptor(keyCap: "⌃ Control R", displayName: "Right Control", compactBadge: "⌃ Right", isModifier: true, isSafeStandalone: true, sortOrder: 11),
        leftOption: Descriptor(keyCap: "⌥ Left", displayName: "Left Option (⌥ Left)", compactBadge: "⌥ Left", isModifier: true, isSafeStandalone: true, sortOrder: 20),
        rightOption: Descriptor(keyCap: "⌥ Right", displayName: "Right Option (⌥ Right)", compactBadge: "⌥ Right", isModifier: true, isSafeStandalone: true, sortOrder: 21),
        leftShift: Descriptor(keyCap: "Shift Left", displayName: "Left Shift", compactBadge: "Shift L", isModifier: true, isSafeStandalone: true, sortOrder: 30),
        rightShift: Descriptor(keyCap: "Shift Right", displayName: "Right Shift", compactBadge: "Shift R", isModifier: true, isSafeStandalone: true, sortOrder: 31),
        leftCommand: Descriptor(keyCap: "⌘ Command", displayName: "Left Command", compactBadge: "⌘ Left", isModifier: true, isSafeStandalone: true, sortOrder: 40),
        rightCommand: Descriptor(keyCap: "⌘ Command R", displayName: "Right Command", compactBadge: "⌘ Right", isModifier: true, isSafeStandalone: true, sortOrder: 41),

        capsLock: Descriptor(keyCap: "Caps Lock", displayName: "Caps Lock", compactBadge: "Caps", isModifier: false, isSafeStandalone: true, sortOrder: 100),
        helpInsert: Descriptor(keyCap: "Insert", displayName: "Insert", compactBadge: "Insert", isModifier: false, isSafeStandalone: true, sortOrder: 101),
        f13: Descriptor(keyCap: "F13", displayName: "F13", compactBadge: "F13", isModifier: false, isSafeStandalone: true, sortOrder: 113),
        f14: Descriptor(keyCap: "F14", displayName: "F14", compactBadge: "F14", isModifier: false, isSafeStandalone: true, sortOrder: 114),
        f15: Descriptor(keyCap: "F15", displayName: "F15", compactBadge: "F15", isModifier: false, isSafeStandalone: true, sortOrder: 115),
        f16: Descriptor(keyCap: "F16", displayName: "F16", compactBadge: "F16", isModifier: false, isSafeStandalone: true, sortOrder: 116),
        f17: Descriptor(keyCap: "F17", displayName: "F17", compactBadge: "F17", isModifier: false, isSafeStandalone: true, sortOrder: 117),
        f18: Descriptor(keyCap: "F18", displayName: "F18", compactBadge: "F18", isModifier: false, isSafeStandalone: true, sortOrder: 118),
        f19: Descriptor(keyCap: "F19", displayName: "F19", compactBadge: "F19", isModifier: false, isSafeStandalone: true, sortOrder: 119),
        f20: Descriptor(keyCap: "F20", displayName: "F20", compactBadge: "F20", isModifier: false, isSafeStandalone: true, sortOrder: 120),

        space: Descriptor(keyCap: "Space", displayName: "Space", compactBadge: "Space", isModifier: false, isSafeStandalone: false, sortOrder: 200),
        tab: Descriptor(keyCap: "Tab", displayName: "Tab", compactBadge: "Tab", isModifier: false, isSafeStandalone: false, sortOrder: 201),
        returnKey: Descriptor(keyCap: "Return", displayName: "Return", compactBadge: "Return", isModifier: false, isSafeStandalone: false, sortOrder: 202),
        delete: Descriptor(keyCap: "Delete", displayName: "Delete", compactBadge: "Del", isModifier: false, isSafeStandalone: false, sortOrder: 203),
        forwardDelete: Descriptor(keyCap: "Fwd Del", displayName: "Forward Delete", compactBadge: "FwdDel", isModifier: false, isSafeStandalone: false, sortOrder: 204),
        escape: Descriptor(keyCap: "Esc", displayName: "Esc", compactBadge: "Esc", isModifier: false, isSafeStandalone: false, sortOrder: 205),
        home: Descriptor(keyCap: "Home", displayName: "Home", compactBadge: "Home", isModifier: false, isSafeStandalone: false, sortOrder: 210),
        end: Descriptor(keyCap: "End", displayName: "End", compactBadge: "End", isModifier: false, isSafeStandalone: false, sortOrder: 211),
        pageUp: Descriptor(keyCap: "Page Up", displayName: "Page Up", compactBadge: "PgUp", isModifier: false, isSafeStandalone: false, sortOrder: 212),
        pageDown: Descriptor(keyCap: "Page Down", displayName: "Page Down", compactBadge: "PgDn", isModifier: false, isSafeStandalone: false, sortOrder: 213),
        leftArrow: Descriptor(keyCap: "Left", displayName: "Left", compactBadge: "Left", isModifier: false, isSafeStandalone: false, sortOrder: 214),
        rightArrow: Descriptor(keyCap: "Right", displayName: "Right", compactBadge: "Right", isModifier: false, isSafeStandalone: false, sortOrder: 215),
        downArrow: Descriptor(keyCap: "Down", displayName: "Down", compactBadge: "Down", isModifier: false, isSafeStandalone: false, sortOrder: 216),
        upArrow: Descriptor(keyCap: "Up", displayName: "Up", compactBadge: "Up", isModifier: false, isSafeStandalone: false, sortOrder: 217),

        f1: Descriptor(keyCap: "F1", displayName: "F1", compactBadge: "F1", isModifier: false, isSafeStandalone: false, sortOrder: 251),
        f2: Descriptor(keyCap: "F2", displayName: "F2", compactBadge: "F2", isModifier: false, isSafeStandalone: false, sortOrder: 252),
        f3: Descriptor(keyCap: "F3", displayName: "F3", compactBadge: "F3", isModifier: false, isSafeStandalone: false, sortOrder: 253),
        f4: Descriptor(keyCap: "F4", displayName: "F4", compactBadge: "F4", isModifier: false, isSafeStandalone: false, sortOrder: 254),
        f5: Descriptor(keyCap: "F5", displayName: "F5", compactBadge: "F5", isModifier: false, isSafeStandalone: false, sortOrder: 255),
        f6: Descriptor(keyCap: "F6", displayName: "F6", compactBadge: "F6", isModifier: false, isSafeStandalone: false, sortOrder: 256),
        f7: Descriptor(keyCap: "F7", displayName: "F7", compactBadge: "F7", isModifier: false, isSafeStandalone: false, sortOrder: 257),
        f8: Descriptor(keyCap: "F8", displayName: "F8", compactBadge: "F8", isModifier: false, isSafeStandalone: false, sortOrder: 258),
        f9: Descriptor(keyCap: "F9", displayName: "F9", compactBadge: "F9", isModifier: false, isSafeStandalone: false, sortOrder: 259),
        f10: Descriptor(keyCap: "F10", displayName: "F10", compactBadge: "F10", isModifier: false, isSafeStandalone: false, sortOrder: 260),
        f11: Descriptor(keyCap: "F11", displayName: "F11", compactBadge: "F11", isModifier: false, isSafeStandalone: false, sortOrder: 261),
        f12: Descriptor(keyCap: "F12", displayName: "F12", compactBadge: "F12", isModifier: false, isSafeStandalone: false, sortOrder: 262),

        keyA: Descriptor(keyCap: "A", displayName: "A", compactBadge: "A", isModifier: false, isSafeStandalone: false, sortOrder: 301),
        keyB: Descriptor(keyCap: "B", displayName: "B", compactBadge: "B", isModifier: false, isSafeStandalone: false, sortOrder: 302),
        keyC: Descriptor(keyCap: "C", displayName: "C", compactBadge: "C", isModifier: false, isSafeStandalone: false, sortOrder: 303),
        keyD: Descriptor(keyCap: "D", displayName: "D", compactBadge: "D", isModifier: false, isSafeStandalone: false, sortOrder: 304),
        keyE: Descriptor(keyCap: "E", displayName: "E", compactBadge: "E", isModifier: false, isSafeStandalone: false, sortOrder: 305),
        keyF: Descriptor(keyCap: "F", displayName: "F", compactBadge: "F", isModifier: false, isSafeStandalone: false, sortOrder: 306),
        keyG: Descriptor(keyCap: "G", displayName: "G", compactBadge: "G", isModifier: false, isSafeStandalone: false, sortOrder: 307),
        keyH: Descriptor(keyCap: "H", displayName: "H", compactBadge: "H", isModifier: false, isSafeStandalone: false, sortOrder: 308),
        keyI: Descriptor(keyCap: "I", displayName: "I", compactBadge: "I", isModifier: false, isSafeStandalone: false, sortOrder: 309),
        keyJ: Descriptor(keyCap: "J", displayName: "J", compactBadge: "J", isModifier: false, isSafeStandalone: false, sortOrder: 310),
        keyK: Descriptor(keyCap: "K", displayName: "K", compactBadge: "K", isModifier: false, isSafeStandalone: false, sortOrder: 311),
        keyL: Descriptor(keyCap: "L", displayName: "L", compactBadge: "L", isModifier: false, isSafeStandalone: false, sortOrder: 312),
        keyM: Descriptor(keyCap: "M", displayName: "M", compactBadge: "M", isModifier: false, isSafeStandalone: false, sortOrder: 313),
        keyN: Descriptor(keyCap: "N", displayName: "N", compactBadge: "N", isModifier: false, isSafeStandalone: false, sortOrder: 314),
        keyO: Descriptor(keyCap: "O", displayName: "O", compactBadge: "O", isModifier: false, isSafeStandalone: false, sortOrder: 315),
        keyP: Descriptor(keyCap: "P", displayName: "P", compactBadge: "P", isModifier: false, isSafeStandalone: false, sortOrder: 316),
        keyQ: Descriptor(keyCap: "Q", displayName: "Q", compactBadge: "Q", isModifier: false, isSafeStandalone: false, sortOrder: 317),
        keyR: Descriptor(keyCap: "R", displayName: "R", compactBadge: "R", isModifier: false, isSafeStandalone: false, sortOrder: 318),
        keyS: Descriptor(keyCap: "S", displayName: "S", compactBadge: "S", isModifier: false, isSafeStandalone: false, sortOrder: 319),
        keyT: Descriptor(keyCap: "T", displayName: "T", compactBadge: "T", isModifier: false, isSafeStandalone: false, sortOrder: 320),
        keyU: Descriptor(keyCap: "U", displayName: "U", compactBadge: "U", isModifier: false, isSafeStandalone: false, sortOrder: 321),
        keyV: Descriptor(keyCap: "V", displayName: "V", compactBadge: "V", isModifier: false, isSafeStandalone: false, sortOrder: 322),
        keyW: Descriptor(keyCap: "W", displayName: "W", compactBadge: "W", isModifier: false, isSafeStandalone: false, sortOrder: 323),
        keyX: Descriptor(keyCap: "X", displayName: "X", compactBadge: "X", isModifier: false, isSafeStandalone: false, sortOrder: 324),
        keyY: Descriptor(keyCap: "Y", displayName: "Y", compactBadge: "Y", isModifier: false, isSafeStandalone: false, sortOrder: 325),
        keyZ: Descriptor(keyCap: "Z", displayName: "Z", compactBadge: "Z", isModifier: false, isSafeStandalone: false, sortOrder: 326),

        key0: Descriptor(keyCap: "0", displayName: "0", compactBadge: "0", isModifier: false, isSafeStandalone: false, sortOrder: 350),
        key1: Descriptor(keyCap: "1", displayName: "1", compactBadge: "1", isModifier: false, isSafeStandalone: false, sortOrder: 351),
        key2: Descriptor(keyCap: "2", displayName: "2", compactBadge: "2", isModifier: false, isSafeStandalone: false, sortOrder: 352),
        key3: Descriptor(keyCap: "3", displayName: "3", compactBadge: "3", isModifier: false, isSafeStandalone: false, sortOrder: 353),
        key4: Descriptor(keyCap: "4", displayName: "4", compactBadge: "4", isModifier: false, isSafeStandalone: false, sortOrder: 354),
        key5: Descriptor(keyCap: "5", displayName: "5", compactBadge: "5", isModifier: false, isSafeStandalone: false, sortOrder: 355),
        key6: Descriptor(keyCap: "6", displayName: "6", compactBadge: "6", isModifier: false, isSafeStandalone: false, sortOrder: 356),
        key7: Descriptor(keyCap: "7", displayName: "7", compactBadge: "7", isModifier: false, isSafeStandalone: false, sortOrder: 357),
        key8: Descriptor(keyCap: "8", displayName: "8", compactBadge: "8", isModifier: false, isSafeStandalone: false, sortOrder: 358),
        key9: Descriptor(keyCap: "9", displayName: "9", compactBadge: "9", isModifier: false, isSafeStandalone: false, sortOrder: 359),

        minus: Descriptor(keyCap: "-", displayName: "-", compactBadge: "-", isModifier: false, isSafeStandalone: false, sortOrder: 400),
        equals: Descriptor(keyCap: "=", displayName: "=", compactBadge: "=", isModifier: false, isSafeStandalone: false, sortOrder: 401),
        leftBracket: Descriptor(keyCap: "[", displayName: "[", compactBadge: "[", isModifier: false, isSafeStandalone: false, sortOrder: 402),
        rightBracket: Descriptor(keyCap: "]", displayName: "]", compactBadge: "]", isModifier: false, isSafeStandalone: false, sortOrder: 403),
        backslash: Descriptor(keyCap: "\\", displayName: "\\", compactBadge: "\\", isModifier: false, isSafeStandalone: false, sortOrder: 404),
        semicolon: Descriptor(keyCap: ";", displayName: ";", compactBadge: ";", isModifier: false, isSafeStandalone: false, sortOrder: 405),
        quote: Descriptor(keyCap: "'", displayName: "'", compactBadge: "'", isModifier: false, isSafeStandalone: false, sortOrder: 406),
        comma: Descriptor(keyCap: ",", displayName: ",", compactBadge: ",", isModifier: false, isSafeStandalone: false, sortOrder: 407),
        period: Descriptor(keyCap: ".", displayName: ".", compactBadge: ".", isModifier: false, isSafeStandalone: false, sortOrder: 408),
        slash: Descriptor(keyCap: "/", displayName: "/", compactBadge: "/", isModifier: false, isSafeStandalone: false, sortOrder: 409),
        grave: Descriptor(keyCap: "`", displayName: "`", compactBadge: "`", isModifier: false, isSafeStandalone: false, sortOrder: 410),
    ]

    public static func isModifier(_ keyCode: UInt16) -> Bool {
        descriptors[keyCode]?.isModifier ?? false
    }

    public static func isSafeStandalone(_ keyCode: UInt16) -> Bool {
        descriptors[keyCode]?.isSafeStandalone ?? false
    }

    public static func isControlKey(_ keyCode: UInt16) -> Bool {
        keyCode == leftControl || keyCode == rightControl
    }

    public static func isOptionKey(_ keyCode: UInt16) -> Bool {
        keyCode == leftOption || keyCode == rightOption
    }

    public static func isShiftKey(_ keyCode: UInt16) -> Bool {
        keyCode == leftShift || keyCode == rightShift
    }

    public static func isCommandKey(_ keyCode: UInt16) -> Bool {
        keyCode == leftCommand || keyCode == rightCommand
    }

    public static func keyCapLabel(for keyCode: UInt16) -> String {
        descriptors[keyCode]?.keyCap ?? "Key \(keyCode)"
    }

    public static func displayPart(for keyCode: UInt16) -> String {
        descriptors[keyCode]?.displayName ?? "Key \(keyCode)"
    }

    public static func badgePart(for keyCode: UInt16) -> String {
        descriptors[keyCode]?.compactBadge ?? "Key \(keyCode)"
    }

    public static func sortCanonical(_ keyCodes: [UInt16]) -> [UInt16] {
        Array(Set(keyCodes)).sorted { lhs, rhs in
            let lOrder = descriptors[lhs]?.sortOrder ?? (1000 + Int(lhs))
            let rOrder = descriptors[rhs]?.sortOrder ?? (1000 + Int(rhs))
            if lOrder != rOrder {
                return lOrder < rOrder
            }
            return lhs < rhs
        }
    }

    public static func formatDisplayName(_ canonicalKeyCodes: [UInt16]) -> String {
        guard canonicalKeyCodes.count > 1 else {
            return canonicalKeyCodes.first.map(displayPart(for:)) ?? ""
        }
        return canonicalKeyCodes.map { code in
            switch code {
            case leftControl: return "Control"
            case leftOption: return "Option"
            case leftShift: return "Shift"
            case leftCommand: return "Command"
            case fnGlobe: return "Fn"
            default: return displayPart(for: code)
            }
        }.joined(separator: " + ")
    }

    public static func formatPillBadge(_ canonicalKeyCodes: [UInt16]) -> String {
        guard canonicalKeyCodes.count > 1 else {
            return canonicalKeyCodes.first.map(badgePart(for:)) ?? ""
        }
        return canonicalKeyCodes.map(badgePart(for:)).joined(separator: " ")
    }
}

/// User-recorded custom global dictation shortcut storing 1 to 3 canonical key codes.
public struct CustomHotkeyBinding: Codable, Equatable, Hashable, Sendable {
    public let keyCodes: [UInt16]

    public init?(keyCodes: [UInt16]) {
        let sorted = HotkeyKeyCatalog.sortCanonical(keyCodes)
        guard !sorted.isEmpty else { return nil }
        self.keyCodes = sorted
    }

    public init(from decoder: any Decoder) throws {
        let container = try decoder.container(keyedBy: CodingKeys.self)
        let decoded = try container.decode([UInt16].self, forKey: .keyCodes)
        let sorted = HotkeyKeyCatalog.sortCanonical(decoded)
        guard !sorted.isEmpty else {
            throw DecodingError.dataCorruptedError(forKey: .keyCodes, in: container, debugDescription: "keyCodes cannot be empty")
        }
        self.keyCodes = sorted
    }

    private enum CodingKeys: String, CodingKey {
        case keyCodes
    }

    public var displayName: String {
        HotkeyKeyCatalog.formatDisplayName(keyCodes)
    }

    public var pillBadge: String {
        HotkeyKeyCatalog.formatPillBadge(keyCodes)
    }

    public var keyCapLabels: [String] {
        keyCodes.map(HotkeyKeyCatalog.keyCapLabel(for:))
    }

    public var containsNonModifierKey: Bool {
        keyCodes.contains { !HotkeyKeyCatalog.isModifier($0) }
    }
}

/// Validation result for candidate custom shortcuts on macOS.
public struct HotkeyValidationResult: Equatable, Sendable {
    public let isValid: Bool
    public let errorMessage: String?
    public let matchingPreset: HotkeyOption?

    public init(isValid: Bool, errorMessage: String? = nil, matchingPreset: HotkeyOption? = nil) {
        self.isValid = isValid
        self.errorMessage = errorMessage
        self.matchingPreset = matchingPreset
    }
}

/// Validates custom shortcuts against typing interference and reserved macOS shortcuts.
public enum CustomHotkeyValidator {
    private static let leftRightPairs: [(UInt16, UInt16)] = [
        (HotkeyKeyCatalog.leftControl, HotkeyKeyCatalog.rightControl),
        (HotkeyKeyCatalog.leftOption, HotkeyKeyCatalog.rightOption),
        (HotkeyKeyCatalog.leftShift, HotkeyKeyCatalog.rightShift),
        (HotkeyKeyCatalog.leftCommand, HotkeyKeyCatalog.rightCommand),
    ]

    public static func validate(_ keyCodes: [UInt16]) -> HotkeyValidationResult {
        let canonical = HotkeyKeyCatalog.sortCanonical(keyCodes)
        guard !canonical.isEmpty else {
            return HotkeyValidationResult(isValid: false, errorMessage: "Press a key or combination to set your shortcut.")
        }

        if canonical.contains(HotkeyKeyCatalog.escape) {
            return HotkeyValidationResult(isValid: false, errorMessage: "Escape cancels dictation and cannot be assigned.")
        }

        if canonical.count > 3 {
            return HotkeyValidationResult(isValid: false, errorMessage: "Use 3 or fewer keys for a shortcut.")
        }

        for (left, right) in leftRightPairs where canonical.contains(left) && canonical.contains(right) {
            return HotkeyValidationResult(isValid: false, errorMessage: "Cannot combine left and right sides of the same key.")
        }

        if canonical.count == 1 {
            if !HotkeyKeyCatalog.isSafeStandalone(canonical[0]) {
                return HotkeyValidationResult(
                    isValid: false,
                    errorMessage: "Include a modifier key or use Caps Lock, Insert, or F13-F20."
                )
            }
        } else if !canonical.contains(where: HotkeyKeyCatalog.isModifier) {
            return HotkeyValidationResult(isValid: false, errorMessage: "Multi-key shortcuts must include Control, Option, Shift, Command, or Fn.")
        }

        if isReservedMacShortcut(canonical) {
            let label = HotkeyKeyCatalog.formatDisplayName(canonical)
            return HotkeyValidationResult(isValid: false, errorMessage: "\(label) is reserved by macOS. Choose another shortcut.")
        }

        return HotkeyValidationResult(isValid: true, errorMessage: nil, matchingPreset: detectPresetMatch(canonical))
    }

    private static func detectPresetMatch(_ canonical: [UInt16]) -> HotkeyOption? {
        guard canonical.count == 1 else { return nil }
        switch canonical[0] {
        case HotkeyKeyCatalog.rightOption: return .rightOption
        case HotkeyKeyCatalog.leftOption: return .leftOption
        case HotkeyKeyCatalog.fnGlobe: return .fnGlobe
        default: return nil
        }
    }

    private static func isReservedMacShortcut(_ keys: [UInt16]) -> Bool {
        let hasCmd = keys.contains(where: HotkeyKeyCatalog.isCommandKey)
        let hasOpt = keys.contains(where: HotkeyKeyCatalog.isOptionKey)
        let hasCtrl = keys.contains(where: HotkeyKeyCatalog.isControlKey)
        let hasShift = keys.contains(where: HotkeyKeyCatalog.isShiftKey)
        let hasFn = keys.contains(HotkeyKeyCatalog.fnGlobe)
        let nonMods = keys.filter { !HotkeyKeyCatalog.isModifier($0) }

        if hasCmd && !hasOpt && !hasCtrl && !hasShift && !hasFn, nonMods.count == 1 {
            let reservedCmd: Set<UInt16> = [
                HotkeyKeyCatalog.keyC, HotkeyKeyCatalog.keyV, HotkeyKeyCatalog.keyX, HotkeyKeyCatalog.keyZ,
                HotkeyKeyCatalog.keyR, HotkeyKeyCatalog.keyA, HotkeyKeyCatalog.keyF, HotkeyKeyCatalog.keyG,
                HotkeyKeyCatalog.keyH, HotkeyKeyCatalog.keyM, HotkeyKeyCatalog.keyN, HotkeyKeyCatalog.keyO,
                HotkeyKeyCatalog.keyP, HotkeyKeyCatalog.keyS, HotkeyKeyCatalog.keyT, HotkeyKeyCatalog.keyW,
                HotkeyKeyCatalog.keyQ, HotkeyKeyCatalog.keyB, HotkeyKeyCatalog.keyI, HotkeyKeyCatalog.keyU,
                HotkeyKeyCatalog.comma, HotkeyKeyCatalog.leftArrow, HotkeyKeyCatalog.rightArrow,
                HotkeyKeyCatalog.upArrow, HotkeyKeyCatalog.downArrow, HotkeyKeyCatalog.space,
                HotkeyKeyCatalog.tab, HotkeyKeyCatalog.equals, HotkeyKeyCatalog.minus,
                HotkeyKeyCatalog.key0, HotkeyKeyCatalog.delete, HotkeyKeyCatalog.forwardDelete,
            ]
            return reservedCmd.contains(nonMods[0])
        }

        if hasCmd && hasShift && !hasOpt && !hasCtrl && !hasFn, nonMods.count == 1 {
            let reservedCmdShift: Set<UInt16> = [
                HotkeyKeyCatalog.keyZ, HotkeyKeyCatalog.keyR, HotkeyKeyCatalog.keyG, HotkeyKeyCatalog.keyT,
                HotkeyKeyCatalog.keyF, HotkeyKeyCatalog.keyQ, HotkeyKeyCatalog.key3, HotkeyKeyCatalog.key4,
                HotkeyKeyCatalog.key5, HotkeyKeyCatalog.leftArrow, HotkeyKeyCatalog.rightArrow,
                HotkeyKeyCatalog.upArrow, HotkeyKeyCatalog.downArrow, HotkeyKeyCatalog.forwardDelete,
            ]
            return reservedCmdShift.contains(nonMods[0])
        }

        if hasCmd && hasOpt && !hasCtrl && !hasShift && !hasFn, nonMods.count == 1 {
            let reservedCmdOpt: Set<UInt16> = [
                HotkeyKeyCatalog.escape, HotkeyKeyCatalog.keyD, HotkeyKeyCatalog.space,
                HotkeyKeyCatalog.keyP, HotkeyKeyCatalog.keyF, HotkeyKeyCatalog.leftArrow,
                HotkeyKeyCatalog.rightArrow,
            ]
            return reservedCmdOpt.contains(nonMods[0])
        }

        if hasCmd && hasCtrl && !hasOpt && !hasShift && !hasFn, nonMods == [HotkeyKeyCatalog.keyF] {
            return true
        }

        if hasFn && !hasCmd && !hasOpt && !hasCtrl && !hasShift,
           nonMods == [HotkeyKeyCatalog.f11] || nonMods == [HotkeyKeyCatalog.f12] {
            return true
        }

        if hasCtrl && !hasCmd && !hasOpt && !hasShift && !hasFn, nonMods.count == 1 {
            let reservedCtrl: Set<UInt16> = [
                HotkeyKeyCatalog.upArrow, HotkeyKeyCatalog.downArrow, HotkeyKeyCatalog.leftArrow,
                HotkeyKeyCatalog.rightArrow, HotkeyKeyCatalog.keyA, HotkeyKeyCatalog.keyE, HotkeyKeyCatalog.keyK,
            ]
            return reservedCtrl.contains(nonMods[0])
        }

        if hasOpt && !hasCmd && !hasCtrl && !hasShift && !hasFn,
           nonMods == [HotkeyKeyCatalog.delete] || nonMods == [HotkeyKeyCatalog.forwardDelete] {
            return true
        }

        return false
    }
}
