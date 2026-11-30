# iWebClassroom Apple Agent

Native Swift client for iPadOS and macOS. It intentionally uses the same local Windows server,
enrollment endpoints, agent headers, SignalR hub methods and classroom command payloads as the
existing Windows agent.

## Targets

- iWebClassroom-iPadOS: teacher and student modes in one app.
- iWebClassroom-macOS: teacher and student modes in one app.
- iWebClassroom-Broadcast: ReplayKit upload extension used by iPadOS after explicit user consent.

The role is never a separate build setting. The server profile (role, classroomId, isShared)
decides whether the UI presents the embedded teacher console or the student/shared-device flow.

## Functional parity

- Uses the existing enrollment, profile, capabilities, room roaming, media and telemetry APIs.
- Uses the existing SignalR commands and JPEG screen-frame protocol without a second server.
- Supports server-assigned teacher, student and shared-device modes from the same app binary.
- Receives teacher screens, presents verified media, shows messages and handles blackout commands.
- Publishes teacher or student screens with ScreenCaptureKit on macOS and ReplayKit on iPadOS.
- Embeds the existing teacher web console when the server assigns the device as a teacher.
- Reconnects automatically and reports the same diagnostic and usage data as the Windows agent.

## Generate the Xcode project

The source of truth is project.yml. On a macOS GitHub runner:

    brew install xcodegen
    cd src/iWebClassroom.Apple
    xcodegen generate
    xcodebuild -project iWebClassroom.xcodeproj -scheme iWebClassroom-iPadOS -showBuildSettings
    xcodebuild -project iWebClassroom.xcodeproj -scheme iWebClassroom-macOS -showBuildSettings

No Apple signing secret belongs in this directory. Bundle identifiers and signing values are
provided by the Apple Developer account and GitHub environment at release time.

## GitHub Actions from Windows

- `.github/workflows/apple-build.yml` generates the Xcode project and builds both platforms
  without signing.
- `.github/workflows/apple-release.yml` uses Xcode cloud signing and can export signed artifacts
  or upload both platforms to TestFlight.
- The complete Apple Developer and GitHub setup for a Windows-only workstation is documented in
  `docs/apple/APPLE-GITHUB-WINDOWS.md`.

## Local server trust

The Windows server exposes its public school CA on the bootstrap HTTP port 7080. Apple platforms
cannot install a root certificate
silently. This client stores that CA inside its sandbox and uses it as a private trust anchor for
HTTPS and WebSocket connections to port 7443. TLS validation is never disabled.

## Platform constraints

- macOS uses ScreenCaptureKit and requires Screen Recording permission.
- iPadOS uses ReplayKit. The teacher can request capture, but the person using the iPad must start
  the system broadcast explicitly.
- iPadOS blackout covers the iWebClassroom app. A true device-wide lock requires a supervised iPad
  and an MDM App Lock command.
- macOS can open the native TextEdit and Calculator equivalents. iPadOS only opens applications
  that expose an approved URL or Universal Link.
