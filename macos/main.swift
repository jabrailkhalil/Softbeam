import AppKit
import SwiftUI

let app = NSApplication.shared
let studio = Studio()
studio.testing = CommandLine.arguments.contains("--self-test")
if studio.testing {
    studio.prefs = Preferences()
    studio.prefs.launchInMenu = true
}
app.setActivationPolicy(.accessory)
app.delegate = studio
app.run()
