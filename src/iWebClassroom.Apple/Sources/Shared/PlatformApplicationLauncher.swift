import Foundation

#if os(macOS)
import AppKit
#elseif os(iOS)
import UIKit
#endif

enum PlatformApplicationLauncher {
    @MainActor
    static func launch(applicationId: String, fileName: String?, arguments: String?) async throws {
        #if os(macOS)
        let bundleIdentifier: String?
        switch applicationId.lowercased() {
        case "notepad": bundleIdentifier = "com.apple.TextEdit"
        case "calculator": bundleIdentifier = "com.apple.calculator"
        default: bundleIdentifier = nil
        }
        if let bundleIdentifier,
           let applicationURL = NSWorkspace.shared.urlForApplication(withBundleIdentifier: bundleIdentifier) {
            try await NSWorkspace.shared.openApplication(
                at: applicationURL,
                configuration: NSWorkspace.OpenConfiguration()
            )
            return
        }
        if let raw = arguments ?? fileName,
           let url = URL(string: raw),
           ["http", "https"].contains(url.scheme?.lowercased() ?? "") {
            NSWorkspace.shared.open(url)
            return
        }
        throw LocalServerError.server(422, "A aplicação \(applicationId) não está configurada neste Mac.")
        #else
        if let raw = arguments ?? fileName,
           let url = URL(string: raw),
           let scheme = url.scheme?.lowercased(),
           ["http", "https"].contains(scheme) {
            let opened = await UIApplication.shared.open(url)
            if opened { return }
        }
        throw LocalServerError.server(
            422,
            "O iPadOS só permite abrir aplicações através de um URL ou Universal Link aprovado."
        )
        #endif
    }
}
