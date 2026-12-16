import AppKit
import SwiftUI

let app = NSApplication.shared
let studio = Studio()
studio.testing = CommandLine.arguments.contains("--self-test")
if studio.testing { studio.prefs = Preferences() }
app.setActivationPolicy(.regular)
app.delegate = studio
app.run()
