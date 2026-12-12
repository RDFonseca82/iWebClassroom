import Security
import SwiftUI
import WebKit

struct TeacherConsoleView: View {
    let serverURL: URL
    let rootCertificate: Data?

    var body: some View {
        PinnedWebView(
            url: URL(string: "/?embedded=agent", relativeTo: serverURL)!.absoluteURL,
            rootCertificate: rootCertificate
        )
        .ignoresSafeArea()
    }
}

#if os(iOS)
private struct PinnedWebView: UIViewRepresentable {
    let url: URL
    let rootCertificate: Data?

    func makeCoordinator() -> Coordinator { Coordinator(rootCertificate: rootCertificate) }
    func makeUIView(context: Context) -> WKWebView {
        let view = WKWebView()
        view.navigationDelegate = context.coordinator
        view.load(URLRequest(url: url))
        return view
    }
    func updateUIView(_ view: WKWebView, context: Context) {
        if view.url != url { view.load(URLRequest(url: url)) }
    }
    final class Coordinator: NSObject, WKNavigationDelegate {
        let rootCertificate: Data?
        init(rootCertificate: Data?) { self.rootCertificate = rootCertificate }
        func webView(
            _ webView: WKWebView,
            didReceive challenge: URLAuthenticationChallenge,
            completionHandler: @escaping (URLSession.AuthChallengeDisposition, URLCredential?) -> Void
        ) {
            handle(challenge, rootCertificate: rootCertificate, completionHandler: completionHandler)
        }
    }
}
#else
private struct PinnedWebView: NSViewRepresentable {
    let url: URL
    let rootCertificate: Data?

    func makeCoordinator() -> Coordinator { Coordinator(rootCertificate: rootCertificate) }
    func makeNSView(context: Context) -> WKWebView {
        let view = WKWebView()
        view.navigationDelegate = context.coordinator
        view.load(URLRequest(url: url))
        return view
    }
    func updateNSView(_ view: WKWebView, context: Context) {
        if view.url != url { view.load(URLRequest(url: url)) }
    }
    final class Coordinator: NSObject, WKNavigationDelegate {
        let rootCertificate: Data?
        init(rootCertificate: Data?) { self.rootCertificate = rootCertificate }
        func webView(
            _ webView: WKWebView,
            didReceive challenge: URLAuthenticationChallenge,
            completionHandler: @escaping (URLSession.AuthChallengeDisposition, URLCredential?) -> Void
        ) {
            handle(challenge, rootCertificate: rootCertificate, completionHandler: completionHandler)
        }
    }
}
#endif

private func handle(
    _ challenge: URLAuthenticationChallenge,
    rootCertificate: Data?,
    completionHandler: @escaping (URLSession.AuthChallengeDisposition, URLCredential?) -> Void
) {
    guard challenge.protectionSpace.authenticationMethod == NSURLAuthenticationMethodServerTrust else {
        completionHandler(.performDefaultHandling, nil)
        return
    }
    guard let rootCertificate else {
        completionHandler(.performDefaultHandling, nil)
        return
    }
    guard let trust = challenge.protectionSpace.serverTrust,
          ServerTrustEvaluator.evaluate(trust, rootCertificate: rootCertificate) else {
        completionHandler(.cancelAuthenticationChallenge, nil)
        return
    }
    completionHandler(.useCredential, URLCredential(trust: trust))
}
