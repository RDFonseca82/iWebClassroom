import AppKit

@MainActor
final class MacBlackoutController {
    private var windows: [NSWindow] = []

    func setEnabled(_ enabled: Bool) {
        windows.forEach { $0.close() }
        windows.removeAll()
        guard enabled else { return }
        windows = NSScreen.screens.map { screen in
            let window = NSWindow(
                contentRect: screen.frame,
                styleMask: .borderless,
                backing: .buffered,
                defer: false,
                screen: screen
            )
            window.level = .screenSaver
            window.backgroundColor = .black
            window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .stationary]
            window.isMovable = false
            window.ignoresMouseEvents = false
            window.makeKeyAndOrderFront(nil)
            return window
        }
    }
}
