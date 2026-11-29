import Foundation
import AppKit

/// Plays subtle system audio cues (start, completion, abort) isolated inside `SvaramSystem`.
@MainActor
public final class SoundCuePlayer {
    public static let shared = SoundCuePlayer()
    public static let startSoundName = "Tink"
    public static let completionSoundName = "Tink"
    public static let abortSoundName = "Pop"

    private lazy var cachedStartSound: NSSound? = NSSound(named: Self.startSoundName)
    private lazy var cachedCompletionSound: NSSound? = NSSound(named: Self.completionSoundName)
    private lazy var cachedAbortSound: NSSound? = NSSound(named: Self.abortSoundName)

    public init() {}

    public func playStart() {
        let sound = cachedStartSound ?? NSSound(named: Self.startSoundName)
        sound?.volume = 0.45
        sound?.stop()
        sound?.play()
    }

    public func playCompletion() {
        let sound = cachedCompletionSound ?? NSSound(named: Self.completionSoundName)
        sound?.volume = 0.65
        sound?.stop()
        sound?.play()
    }

    public func playAbort() {
        let sound = cachedAbortSound ?? NSSound(named: Self.abortSoundName)
        sound?.volume = 0.65
        sound?.stop()
        sound?.play()
    }
}
