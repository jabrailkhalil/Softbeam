import AppKit
import SwiftUI

let app = NSApplication.shared
let studio = Studio()
if CommandLine.arguments.contains("--self-test") {
    studio.testing = true
    app.setActivationPolicy(.accessory)
    app.finishLaunching()
    checkMac(studio)
} else {
    app.setActivationPolicy(.regular)
    app.delegate = studio
    app.run()
}
