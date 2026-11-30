import AppKit
import CoreImage
import CoreMedia
@preconcurrency import ScreenCaptureKit

final class MacScreenCaptureService: NSObject, SCStreamOutput, @unchecked Sendable {
    typealias FrameHandler = @Sendable (Data) async throws -> Void

    private let queue = DispatchQueue(label: "app.iwebclassroom.capture", qos: .userInitiated)
    private let context = CIContext()
    private let lock = NSLock()
    private var stream: SCStream?
    private var frameHandler: FrameHandler?
    private var lastFrame = Date.distantPast
    private var previousJPEG: Data?

    func start(displayIndex: Int, frameHandler: @escaping FrameHandler) async throws {
        await stop()
        let content = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: true)
        guard !content.displays.isEmpty else {
            throw LocalServerError.server(422, "Não foi encontrado nenhum monitor para partilhar.")
        }
        let display = content.displays[min(max(0, displayIndex), content.displays.count - 1)]
        let scale = min(1, min(1024 / Double(display.width), 720 / Double(display.height)))
        let configuration = SCStreamConfiguration()
        configuration.width = max(1, Int(Double(display.width) * scale))
        configuration.height = max(1, Int(Double(display.height) * scale))
        configuration.minimumFrameInterval = CMTime(value: 1, timescale: 6)
        configuration.queueDepth = 3
        configuration.pixelFormat = kCVPixelFormatType_32BGRA
        configuration.showsCursor = true
        configuration.capturesAudio = false
        let filter = SCContentFilter(display: display, excludingApplications: [], exceptingWindows: [])
        let newStream = SCStream(filter: filter, configuration: configuration, delegate: nil)
        try newStream.addStreamOutput(self, type: .screen, sampleHandlerQueue: queue)
        lock.withCaptureLock {
            self.frameHandler = frameHandler
            self.stream = newStream
            self.lastFrame = .distantPast
            self.previousJPEG = nil
        }
        try await newStream.startCapture()
    }

    func stop() async {
        let current = lock.withCaptureLock { () -> SCStream? in
            let current = stream
            stream = nil
            frameHandler = nil
            return current
        }
        try? await current?.stopCapture()
    }

    func stream(
        _ stream: SCStream,
        didOutputSampleBuffer sampleBuffer: CMSampleBuffer,
        of outputType: SCStreamOutputType
    ) {
        guard outputType == .screen,
              sampleBuffer.isValid,
              let imageBuffer = sampleBuffer.imageBuffer else { return }
        let now = Date()
        let handler = lock.withCaptureLock { () -> FrameHandler? in
            guard now.timeIntervalSince(lastFrame) >= 0.16 else { return nil }
            lastFrame = now
            return frameHandler
        }
        guard let handler else { return }
        let image = CIImage(cvImageBuffer: imageBuffer)
        guard let cgImage = context.createCGImage(image, from: image.extent) else { return }
        let bitmap = NSBitmapImageRep(cgImage: cgImage)
        guard let jpeg = bitmap.representation(using: .jpeg, properties: [.compressionFactor: 0.44]) else { return }
        let shouldSend = lock.withCaptureLock { () -> Bool in
            guard previousJPEG != jpeg else { return false }
            previousJPEG = jpeg
            return true
        }
        guard shouldSend else { return }
        Task { try? await handler(jpeg) }
    }
}
private extension NSLock {
    func withCaptureLock<T>(_ body: () -> T) -> T {
        lock()
        defer { unlock() }
        return body()
    }
}
