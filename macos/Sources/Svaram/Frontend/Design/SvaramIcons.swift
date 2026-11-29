// GENERATED FILE - DO NOT EDIT BY HAND
// Source: design-system/icons/*.svg via design-system/scripts/sync-tokens.mjs

import SwiftUI

public enum SvaramPathOp: Sendable {
    case move(CGFloat, CGFloat)
    case line(CGFloat, CGFloat)
    case curve(CGFloat, CGFloat, CGFloat, CGFloat, CGFloat, CGFloat)
    case close
}

public enum SvaramIconName: String, CaseIterable, Sendable {
    case mic = "mic"
    case history = "history"
    case book = "book"
    case sliders = "sliders"
    case help = "help"
    case waveform = "waveform"
    case compass = "compass"
    case terminal = "terminal"
    case feather = "feather"
    case list = "list"
    case briefcase = "briefcase"
    case compress = "compress"
    case expand = "expand"
    case stop = "stop"
    case check = "check"
    case close = "close"
    case copy = "copy"
    case clipboard = "clipboard"
    case micPlus = "mic-plus"
    case trash = "trash"
    case search = "search"
    case plus = "plus"
    case keyboard = "keyboard"
    case globe = "globe"
    case shieldCheck = "shield-check"
    case alert = "alert"
    case refresh = "refresh"
    case chevronDown = "chevron-down"
    case external = "external"
    case pill = "pill"
    case bolt = "bolt"

    public var operations: [SvaramPathOp] {
        switch self {
        case .mic:
            return [
                .move(12.000, 2.000),
                .line(12.000, 2.000),
                .curve(13.657, 2.000, 15.000, 3.343, 15.000, 5.000),
                .line(15.000, 10.000),
                .curve(15.000, 11.657, 13.657, 13.000, 12.000, 13.000),
                .line(12.000, 13.000),
                .curve(10.343, 13.000, 9.000, 11.657, 9.000, 10.000),
                .line(9.000, 5.000),
                .curve(9.000, 3.343, 10.343, 2.000, 12.000, 2.000),
                .close,
                .move(19.000, 10.000),
                .line(19.000, 12.000),
                .curve(19.000, 15.866, 15.866, 19.000, 12.000, 19.000),
                .curve(8.134, 19.000, 5.000, 15.866, 5.000, 12.000),
                .line(5.000, 10.000),
                .move(12.000, 19.000),
                .line(12.000, 22.000),
                .move(8.000, 22.000),
                .line(16.000, 22.000)
            ]
        case .history:
            return [
                .move(3.000, 12.000),
                .curve(3.000, 16.970, 7.030, 21.000, 12.000, 21.000),
                .curve(16.970, 21.000, 21.000, 16.970, 21.000, 12.000),
                .curve(21.000, 7.030, 16.970, 3.000, 12.000, 3.000),
                .curve(9.500, 3.000, 7.220, 4.020, 5.580, 5.680),
                .line(3.000, 8.000),
                .move(3.000, 3.000),
                .line(3.000, 8.000),
                .line(8.000, 8.000),
                .move(12.000, 7.000),
                .line(12.000, 12.000),
                .line(15.000, 14.000)
            ]
        case .book:
            return [
                .move(2.000, 4.000),
                .line(8.000, 4.000),
                .curve(10.210, 4.000, 12.000, 5.790, 12.000, 8.000),
                .line(12.000, 20.000),
                .curve(12.000, 18.340, 10.660, 17.000, 9.000, 17.000),
                .line(2.000, 17.000),
                .line(2.000, 4.000),
                .close,
                .move(22.000, 4.000),
                .line(16.000, 4.000),
                .curve(13.790, 4.000, 12.000, 5.790, 12.000, 8.000),
                .line(12.000, 20.000),
                .curve(12.000, 18.340, 13.340, 17.000, 15.000, 17.000),
                .line(22.000, 17.000),
                .line(22.000, 4.000),
                .close
            ]
        case .sliders:
            return [
                .move(21.000, 4.000),
                .line(14.000, 4.000),
                .move(10.000, 4.000),
                .line(3.000, 4.000),
                .move(21.000, 12.000),
                .line(12.000, 12.000),
                .move(8.000, 12.000),
                .line(3.000, 12.000),
                .move(21.000, 20.000),
                .line(16.000, 20.000),
                .move(12.000, 20.000),
                .line(3.000, 20.000),
                .move(14.000, 2.000),
                .line(14.000, 6.000),
                .move(8.000, 10.000),
                .line(8.000, 14.000),
                .move(16.000, 18.000),
                .line(16.000, 22.000)
            ]
        case .help:
            return [
                .move(12.000, 3.000),
                .curve(16.971, 3.000, 21.000, 7.029, 21.000, 12.000),
                .curve(21.000, 16.971, 16.971, 21.000, 12.000, 21.000),
                .curve(7.029, 21.000, 3.000, 16.971, 3.000, 12.000),
                .curve(3.000, 7.029, 7.029, 3.000, 12.000, 3.000),
                .close,
                .move(9.100, 9.000),
                .curve(9.600, 7.450, 11.150, 6.550, 12.750, 6.950),
                .curve(14.100, 7.300, 15.000, 8.500, 15.000, 9.850),
                .curve(15.000, 11.800, 12.000, 12.500, 12.000, 12.500),
                .move(12.000, 16.500),
                .line(12.010, 16.500)
            ]
        case .waveform:
            return [
                .move(3.000, 12.000),
                .line(5.000, 12.000),
                .move(7.000, 8.000),
                .line(7.000, 16.000),
                .move(11.000, 4.000),
                .line(11.000, 20.000),
                .move(15.000, 9.000),
                .line(15.000, 15.000),
                .move(19.000, 6.000),
                .line(19.000, 18.000),
                .move(21.000, 12.000),
                .line(22.000, 12.000)
            ]
        case .compass:
            return [
                .move(12.000, 3.000),
                .curve(16.971, 3.000, 21.000, 7.029, 21.000, 12.000),
                .curve(21.000, 16.971, 16.971, 21.000, 12.000, 21.000),
                .curve(7.029, 21.000, 3.000, 16.971, 3.000, 12.000),
                .curve(3.000, 7.029, 7.029, 3.000, 12.000, 3.000),
                .close,
                .move(16.240, 7.760),
                .line(14.120, 14.120),
                .line(7.760, 16.240),
                .line(9.880, 9.880),
                .line(16.240, 7.760),
                .close
            ]
        case .terminal:
            return [
                .move(5.000, 4.000),
                .line(19.000, 4.000),
                .curve(20.105, 4.000, 21.000, 4.895, 21.000, 6.000),
                .line(21.000, 18.000),
                .curve(21.000, 19.105, 20.105, 20.000, 19.000, 20.000),
                .line(5.000, 20.000),
                .curve(3.895, 20.000, 3.000, 19.105, 3.000, 18.000),
                .line(3.000, 6.000),
                .curve(3.000, 4.895, 3.895, 4.000, 5.000, 4.000),
                .close,
                .move(7.000, 15.000),
                .line(10.000, 12.000),
                .line(7.000, 9.000),
                .move(13.000, 15.000),
                .line(17.000, 15.000)
            ]
        case .feather:
            return [
                .move(20.240, 12.240),
                .curve(22.580, 9.900, 22.580, 6.100, 20.240, 3.760),
                .curve(17.900, 1.420, 14.100, 1.420, 11.760, 3.760),
                .line(5.000, 10.500),
                .line(5.000, 19.000),
                .line(13.500, 19.000),
                .line(20.240, 12.240),
                .close,
                .move(16.000, 8.000),
                .line(2.000, 22.000),
                .move(17.500, 15.000),
                .line(9.000, 15.000)
            ]
        case .list:
            return [
                .move(8.000, 6.000),
                .line(21.000, 6.000),
                .move(8.000, 12.000),
                .line(21.000, 12.000),
                .move(8.000, 18.000),
                .line(21.000, 18.000),
                .move(3.000, 6.000),
                .line(3.010, 6.000),
                .move(3.000, 12.000),
                .line(3.010, 12.000),
                .move(3.000, 18.000),
                .line(3.010, 18.000)
            ]
        case .briefcase:
            return [
                .move(4.000, 7.000),
                .line(20.000, 7.000),
                .curve(21.105, 7.000, 22.000, 7.895, 22.000, 9.000),
                .line(22.000, 19.000),
                .curve(22.000, 20.105, 21.105, 21.000, 20.000, 21.000),
                .line(4.000, 21.000),
                .curve(2.895, 21.000, 2.000, 20.105, 2.000, 19.000),
                .line(2.000, 9.000),
                .curve(2.000, 7.895, 2.895, 7.000, 4.000, 7.000),
                .close,
                .move(16.000, 21.000),
                .line(16.000, 5.000),
                .curve(16.000, 3.900, 15.100, 3.000, 14.000, 3.000),
                .line(10.000, 3.000),
                .curve(8.900, 3.000, 8.000, 3.900, 8.000, 5.000),
                .line(8.000, 21.000)
            ]
        case .compress:
            return [
                .move(4.000, 14.000),
                .line(10.000, 14.000),
                .line(10.000, 20.000),
                .move(20.000, 10.000),
                .line(14.000, 10.000),
                .line(14.000, 4.000),
                .move(14.000, 10.000),
                .line(21.000, 3.000),
                .move(3.000, 21.000),
                .line(10.000, 14.000)
            ]
        case .expand:
            return [
                .move(3.000, 6.000),
                .line(21.000, 6.000),
                .move(3.000, 10.000),
                .line(17.000, 10.000),
                .move(3.000, 14.000),
                .line(21.000, 14.000),
                .move(3.000, 18.000),
                .line(14.000, 18.000)
            ]
        case .stop:
            return [
                .move(8.000, 6.000),
                .line(16.000, 6.000),
                .curve(17.105, 6.000, 18.000, 6.895, 18.000, 8.000),
                .line(18.000, 16.000),
                .curve(18.000, 17.105, 17.105, 18.000, 16.000, 18.000),
                .line(8.000, 18.000),
                .curve(6.895, 18.000, 6.000, 17.105, 6.000, 16.000),
                .line(6.000, 8.000),
                .curve(6.000, 6.895, 6.895, 6.000, 8.000, 6.000),
                .close
            ]
        case .check:
            return [
                .move(20.000, 6.000),
                .line(9.000, 17.000),
                .line(4.000, 12.000)
            ]
        case .close:
            return [
                .move(18.000, 6.000),
                .line(6.000, 18.000),
                .move(6.000, 6.000),
                .line(18.000, 18.000)
            ]
        case .copy:
            return [
                .move(11.000, 9.000),
                .line(19.000, 9.000),
                .curve(20.105, 9.000, 21.000, 9.895, 21.000, 11.000),
                .line(21.000, 19.000),
                .curve(21.000, 20.105, 20.105, 21.000, 19.000, 21.000),
                .line(11.000, 21.000),
                .curve(9.895, 21.000, 9.000, 20.105, 9.000, 19.000),
                .line(9.000, 11.000),
                .curve(9.000, 9.895, 9.895, 9.000, 11.000, 9.000),
                .close,
                .move(5.000, 15.000),
                .line(4.000, 15.000),
                .curve(2.900, 15.000, 2.000, 14.100, 2.000, 13.000),
                .line(2.000, 4.000),
                .curve(2.000, 2.900, 2.900, 2.000, 4.000, 2.000),
                .line(13.000, 2.000),
                .curve(14.100, 2.000, 15.000, 2.900, 15.000, 4.000),
                .line(15.000, 5.000)
            ]
        case .clipboard:
            return [
                .move(9.000, 2.000),
                .line(15.000, 2.000),
                .curve(15.552, 2.000, 16.000, 2.448, 16.000, 3.000),
                .line(16.000, 5.000),
                .curve(16.000, 5.552, 15.552, 6.000, 15.000, 6.000),
                .line(9.000, 6.000),
                .curve(8.448, 6.000, 8.000, 5.552, 8.000, 5.000),
                .line(8.000, 3.000),
                .curve(8.000, 2.448, 8.448, 2.000, 9.000, 2.000),
                .close,
                .move(16.000, 4.000),
                .line(18.000, 4.000),
                .curve(19.100, 4.000, 20.000, 4.900, 20.000, 6.000),
                .line(20.000, 20.000),
                .curve(20.000, 21.100, 19.100, 22.000, 18.000, 22.000),
                .line(6.000, 22.000),
                .curve(4.900, 22.000, 4.000, 21.100, 4.000, 20.000),
                .line(4.000, 6.000),
                .curve(4.000, 4.900, 4.900, 4.000, 6.000, 4.000),
                .line(8.000, 4.000)
            ]
        case .micPlus:
            return [
                .move(9.000, 2.000),
                .line(9.000, 2.000),
                .curve(10.657, 2.000, 12.000, 3.343, 12.000, 5.000),
                .line(12.000, 9.000),
                .curve(12.000, 10.657, 10.657, 12.000, 9.000, 12.000),
                .line(9.000, 12.000),
                .curve(7.343, 12.000, 6.000, 10.657, 6.000, 9.000),
                .line(6.000, 5.000),
                .curve(6.000, 3.343, 7.343, 2.000, 9.000, 2.000),
                .close,
                .move(15.000, 9.000),
                .line(15.000, 11.000),
                .curve(15.000, 14.310, 12.310, 17.000, 9.000, 17.000),
                .curve(5.690, 17.000, 3.000, 14.310, 3.000, 11.000),
                .line(3.000, 9.000),
                .move(9.000, 17.000),
                .line(9.000, 21.000),
                .move(19.000, 3.000),
                .line(19.000, 9.000),
                .move(16.000, 6.000),
                .line(22.000, 6.000)
            ]
        case .trash:
            return [
                .move(3.000, 6.000),
                .line(5.000, 6.000),
                .line(21.000, 6.000),
                .move(19.000, 6.000),
                .line(19.000, 20.000),
                .curve(19.000, 21.100, 18.100, 22.000, 17.000, 22.000),
                .line(7.000, 22.000),
                .curve(5.900, 22.000, 5.000, 21.100, 5.000, 20.000),
                .line(5.000, 6.000),
                .move(8.000, 6.000),
                .line(8.000, 4.000),
                .curve(8.000, 2.900, 8.900, 2.000, 10.000, 2.000),
                .line(14.000, 2.000),
                .curve(15.100, 2.000, 16.000, 2.900, 16.000, 4.000),
                .line(16.000, 6.000)
            ]
        case .search:
            return [
                .move(11.000, 4.000),
                .curve(14.866, 4.000, 18.000, 7.134, 18.000, 11.000),
                .curve(18.000, 14.866, 14.866, 18.000, 11.000, 18.000),
                .curve(7.134, 18.000, 4.000, 14.866, 4.000, 11.000),
                .curve(4.000, 7.134, 7.134, 4.000, 11.000, 4.000),
                .close,
                .move(21.000, 21.000),
                .line(16.650, 16.650)
            ]
        case .plus:
            return [
                .move(12.000, 5.000),
                .line(12.000, 19.000),
                .move(5.000, 12.000),
                .line(19.000, 12.000)
            ]
        case .keyboard:
            return [
                .move(4.000, 4.000),
                .line(20.000, 4.000),
                .curve(21.105, 4.000, 22.000, 4.895, 22.000, 6.000),
                .line(22.000, 18.000),
                .curve(22.000, 19.105, 21.105, 20.000, 20.000, 20.000),
                .line(4.000, 20.000),
                .curve(2.895, 20.000, 2.000, 19.105, 2.000, 18.000),
                .line(2.000, 6.000),
                .curve(2.000, 4.895, 2.895, 4.000, 4.000, 4.000),
                .close,
                .move(6.000, 8.000),
                .line(6.010, 8.000),
                .move(10.000, 8.000),
                .line(10.010, 8.000),
                .move(14.000, 8.000),
                .line(14.010, 8.000),
                .move(18.000, 8.000),
                .line(18.010, 8.000),
                .move(7.000, 16.000),
                .line(17.000, 16.000)
            ]
        case .globe:
            return [
                .move(12.000, 3.000),
                .curve(16.971, 3.000, 21.000, 7.029, 21.000, 12.000),
                .curve(21.000, 16.971, 16.971, 21.000, 12.000, 21.000),
                .curve(7.029, 21.000, 3.000, 16.971, 3.000, 12.000),
                .curve(3.000, 7.029, 7.029, 3.000, 12.000, 3.000),
                .close,
                .move(3.000, 12.000),
                .line(21.000, 12.000),
                .move(12.000, 3.000),
                .curve(14.500, 5.700, 15.800, 8.800, 15.800, 12.000),
                .curve(15.800, 15.200, 14.500, 18.300, 12.000, 21.000),
                .curve(9.500, 18.300, 8.200, 15.200, 8.200, 12.000),
                .curve(8.200, 8.800, 9.500, 5.700, 12.000, 3.000),
                .close
            ]
        case .shieldCheck:
            return [
                .move(12.000, 22.000),
                .curve(12.000, 22.000, 20.000, 18.000, 20.000, 12.000),
                .line(20.000, 5.000),
                .line(12.000, 2.000),
                .line(4.000, 5.000),
                .line(4.000, 12.000),
                .curve(4.000, 18.000, 12.000, 22.000, 12.000, 22.000),
                .close,
                .move(9.000, 12.000),
                .line(11.000, 14.000),
                .line(15.000, 10.000)
            ]
        case .alert:
            return [
                .move(10.290, 3.860),
                .line(1.820, 18.000),
                .curve(1.070, 19.300, 2.010, 20.950, 3.530, 20.950),
                .line(20.470, 20.950),
                .curve(21.990, 20.950, 22.930, 19.300, 22.180, 18.000),
                .line(13.710, 3.860),
                .curve(12.950, 2.550, 11.050, 2.550, 10.290, 3.860),
                .close,
                .move(12.000, 9.000),
                .line(12.000, 13.000),
                .move(12.000, 17.000),
                .line(12.010, 17.000)
            ]
        case .refresh:
            return [
                .move(3.000, 12.000),
                .curve(3.000, 16.970, 7.030, 21.000, 12.000, 21.000),
                .curve(16.970, 21.000, 21.000, 16.970, 21.000, 12.000),
                .curve(21.000, 7.030, 16.970, 3.000, 12.000, 3.000),
                .curve(9.370, 3.000, 7.000, 4.130, 5.360, 5.930),
                .line(3.000, 8.000),
                .move(3.000, 3.000),
                .line(3.000, 8.000),
                .line(8.000, 8.000)
            ]
        case .chevronDown:
            return [
                .move(6.000, 9.000),
                .line(12.000, 15.000),
                .line(18.000, 9.000)
            ]
        case .external:
            return [
                .move(7.000, 17.000),
                .line(17.000, 7.000),
                .move(7.000, 7.000),
                .line(17.000, 7.000),
                .line(17.000, 17.000)
            ]
        case .pill:
            return [
                .move(7.000, 7.000),
                .line(17.000, 7.000),
                .curve(19.761, 7.000, 22.000, 9.239, 22.000, 12.000),
                .line(22.000, 12.000),
                .curve(22.000, 14.761, 19.761, 17.000, 17.000, 17.000),
                .line(7.000, 17.000),
                .curve(4.239, 17.000, 2.000, 14.761, 2.000, 12.000),
                .line(2.000, 12.000),
                .curve(2.000, 9.239, 4.239, 7.000, 7.000, 7.000),
                .close,
                .move(7.000, 11.000),
                .line(7.000, 13.000),
                .move(10.500, 10.000),
                .line(10.500, 14.000),
                .move(14.000, 10.500),
                .line(14.000, 13.500),
                .move(17.500, 11.000),
                .line(17.500, 13.000)
            ]
        case .bolt:
            return [
                .move(13.000, 2.000),
                .line(3.000, 14.000),
                .line(12.000, 14.000),
                .line(11.000, 22.000),
                .line(21.000, 10.000),
                .line(12.000, 10.000),
                .line(13.000, 2.000),
                .close
            ]
        }
    }
}

public struct SvaramIconShape: Shape {
    public let ops: [SvaramPathOp]

    public init(ops: [SvaramPathOp]) {
        self.ops = ops
    }

    public func path(in rect: CGRect) -> Path {
        let side = min(rect.width, rect.height)
        let scale = side / 24.0
        let ox = rect.minX + (rect.width - side) / 2.0
        let oy = rect.minY + (rect.height - side) / 2.0

        var p = Path()
        for op in ops {
            switch op {
            case .move(let x, let y):
                p.move(to: CGPoint(x: ox + x * scale, y: oy + y * scale))
            case .line(let x, let y):
                p.addLine(to: CGPoint(x: ox + x * scale, y: oy + y * scale))
            case .curve(let x1, let y1, let x2, let y2, let x, let y):
                p.addCurve(
                    to: CGPoint(x: ox + x * scale, y: oy + y * scale),
                    control1: CGPoint(x: ox + x1 * scale, y: oy + y1 * scale),
                    control2: CGPoint(x: ox + x2 * scale, y: oy + y2 * scale)
                )
            case .close:
                p.closeSubpath()
            }
        }
        return p
    }
}

public struct SvaramIcon: View {
    public let name: SvaramIconName
    public var size: CGFloat
    public var lineWidth: CGFloat

    public init(_ name: SvaramIconName, size: CGFloat = 16, lineWidth: CGFloat = SvaramTokens.iconStrokeWidth) {
        self.name = name
        self.size = size
        self.lineWidth = lineWidth
    }

    public var body: some View {
        SvaramIconShape(ops: name.operations)
            .stroke(
                style: StrokeStyle(
                    lineWidth: lineWidth,
                    lineCap: .round,
                    lineJoin: .round
                )
            )
            .frame(width: size, height: size)
    }
}
