import Foundation
import UserNotifications

#if os(macOS)
import CoreGraphics
#endif

enum ApplePermissionManager {
    private static let requestedKey = "permissions.initial-request.completed"

    static func requestAfterRegistration() async {
        guard !UserDefaults.standard.bool(forKey: requestedKey) else { return }
        _ = try? await UNUserNotificationCenter.current().requestAuthorization(
            options: [.alert, .badge, .sound]
        )
        #if os(macOS)
        if !CGPreflightScreenCaptureAccess() {
            _ = await MainActor.run { CGRequestScreenCaptureAccess() }
        }
        #endif
        UserDefaults.standard.set(true, forKey: requestedKey)
    }
}
