import AppKit
import ServiceManagement

final class MacAppDelegate: NSObject, NSApplicationDelegate {
    func applicationShouldTerminateAfterLastWindowClosed(_ sender: NSApplication) -> Bool {
        false
    }
}

@MainActor
enum MacBackgroundAgent {
    static func enableLaunchAtLogin() {
        let service = SMAppService.mainApp
        guard service.status == .notRegistered else { return }
        do {
            try service.register()
        } catch {
            // The agent still stays alive behind its menu bar item for this login session.
            // macOS may require the user to approve the item in Login Items.
        }
    }
}
