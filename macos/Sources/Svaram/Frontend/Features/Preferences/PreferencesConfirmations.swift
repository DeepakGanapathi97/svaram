import SwiftUI

/// Local confirmation state for destructive Preferences actions (no `@State` macro plugin in this toolchain).
@MainActor
final class PreferencesConfirmationModel: ObservableObject {
    @Published var isConfirming = false
}
