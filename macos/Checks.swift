import AppKit
import SwiftUI

func checkMac(_ s: Studio) {
    func snapshot(_ view: NSView, _ name: String) {
        view.layoutSubtreeIfNeeded()
        RunLoop.main.run(until: Date().addingTimeInterval(0.15))
        let image = view.bitmapImageRepForCachingDisplay(in: view.bounds)!
        view.cacheDisplay(in: view.bounds, to: image)
        let data = image.representation(using: .png, properties: [:])!
        try! data.write(to: URL(fileURLWithPath: "obj/mac-\(name).png"))
    }
    var p = Preferences()
    precondition(!p.monitor("1").enabled && p.monitor("1").shade == 0)
    let temporary=FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
    var brightness:Int32=9
    let fake=BrightnessPort(read:{Reading(value:brightness,maximum:100,route:2)},set:{ brightness=$0.value; return true })
    let channel=BrightnessSession(file:temporary)
    precondition(channel.sync(fake,target:45) == .raised(45,9) && brightness == 45)
    precondition(channel.sync(fake,target:61) == .raised(61,9))
    precondition(BrightnessSession(file:temporary).sync(fake,target:nil) == .ready(9) && brightness == 9)
    let check=BrightnessSession(file:temporary)
    precondition(check.sync(fake,target:38) == .raised(38,9))
    brightness=15
    precondition(check.sync(fake,target:38) == .manual(15))
    precondition(check.sync(fake,target:nil) == .ready(15) && !check.pending && brightness == 15)
    precondition(check.sync(fake,target:10) == .ready(15) && brightness == 15)
    p.monitors=["2":MonitorOptions(enabled:true,target:45,shade:0)]
    p.display = "*"
    p.validate(["1","2"])
    p.change(["1","2"]) { $0.mode = .softbox }
    precondition(p.shape(on: "1", primary: true) == .frame && p.shape(on: "2", primary: false) == .softbox)
    p.edit = "2"
    p.change(["1","2"]) { $0.light.brightness = 25; $0.light.kelvin = 3200; $0.clearDock = false }
    precondition(p.profile("1").light.brightness == 92 && p.profile("2").light.brightness == 25)
    p.edit = "*"
    p.change(["1","2"]) { $0.light.width = 24 }
    let restored = try! JSONDecoder().decode(Preferences.self,from: JSONEncoder().encode(p))
    precondition(restored.monitor("2").enabled && !restored.monitor("1").enabled)
    precondition(restored.closeChoice == nil && !restored.startsHidden(atLogin:false))
    for login in [true,false] {
        for manual in [true,false] {
            var launch = restored
            launch.loginInMenu = login
            launch.launchInMenu = manual
            let decoded = try! JSONDecoder().decode(Preferences.self,from: JSONEncoder().encode(launch))
            precondition(decoded.startsHidden(atLogin:true) == login && decoded.startsHidden(atLogin:false) == manual)
        }
    }
    var saved = restored
    saved.closeChoice = .quit
    let restoredQuit = try! JSONDecoder().decode(Preferences.self,from: JSONEncoder().encode(saved))
    precondition(restoredQuit.closeChoice == .quit && restoredQuit.profile("2") == p.profile("2"))
    precondition(restored.profile("1").light.width == 24 && restored.profile("2").light.width == 24)
    precondition(restored.profile("1").light.kelvin == 5600 && restored.profile("2").light.kelvin == 3200)
    p.validate(["1"])
    precondition(p.profile("1").mode == .frame && p.profile("1").clearDock && p.profile("1").follow)
    let latest = Release(tag_name:"v1.10.0", prerelease:false, draft:false, assets:[.init(name:Release.file,state:"uploaded")])
    precondition(latest.newer && latest.download?.host == "github.com")
    precondition(Release(tag_name:"v2.0.0/evil",prerelease:false,draft:false,assets:latest.assets).download == nil)
    precondition(Release(tag_name:"v2.0.0",prerelease:true,draft:false,assets:latest.assets).download == nil)
    s.update = latest
    s.later(skip:true)
    precondition(s.prefs.skipped == latest.tag_name && s.update == nil)
    guard let screen = NSScreen.screens.first else { fatalError("No screen") }
    precondition(!s.panel.isVisible && !s.active && s.layers.isEmpty)
    s.show()
    precondition(s.panel.isVisible)
    s.prefs.change(s.ids) { $0.light.brightness = 1 }
    s.command(0)
    precondition(s.active && s.layers[screen.beamID]?.frame == screen.visibleFrame)
    precondition(s.layers[screen.beamID]?.ignoresMouseEvents == true)
    for ru in [true, false] {
        s.prefs.russian = ru
        s.panel.performClose(nil)
        RunLoop.main.run(until: Date().addingTimeInterval(0.45))
        guard let sheet = s.panel.attachedSheet, let view = sheet.contentView else {
            fatalError("Closing the window must ask before exiting")
        }
        snapshot(view, ru ? "ru-close" : "en-close")
        s.panel.endSheet(sheet, returnCode: .alertThirdButtonReturn)
        RunLoop.main.run(until: Date().addingTimeInterval(0.45))
        precondition(s.panel.attachedSheet == nil && s.panel.isVisible && s.active && s.prefs.closeChoice == nil)
    }
    s.finishClose(.hide, remember: false)
    precondition(!s.panel.isVisible && s.active && s.prefs.closeChoice == nil)
    s.show()
    s.finishClose(.hide, remember: true)
    precondition(!s.panel.isVisible && s.active && s.prefs.closeChoice == .hide)
    s.show()
    s.panel.performClose(nil)
    precondition(!s.panel.isVisible && s.active && s.layers[screen.beamID]?.isVisible == true)
    s.prefs.closeChoice = nil
    s.show()
    s.prefs.change(s.ids) { $0.clearDock = false }
    precondition(s.layers[screen.beamID]?.frame == screen.frame)
    s.command(0)
    precondition(!s.active && s.layers.isEmpty)
    let layer = LightLayer(area: screen.visibleFrame)
    precondition(layer.ignoresMouseEvents && !layer.canBecomeKey && layer.frame == screen.visibleFrame)
    layer.follow(CGPoint(x: layer.frame.minX + 18, y: layer.frame.midY))
    precondition(layer.beam.pointer?.x == 18)
    layer.follow(nil)
    precondition(layer.beam.pointer == nil)
    layer.setFrame(screen.frame, display: true)
    precondition(layer.frame == screen.frame)
    let c = CGContext(data:nil, width:640, height:360, bitsPerComponent:8, bytesPerRow:2560,
                      space: CGColorSpaceCreateDeviceRGB(), bitmapInfo:CGImageAlphaInfo.premultipliedLast.rawValue)!
    func alpha(_ x:Int, _ y:Int) -> UInt8 { c.data!.assumingMemoryBound(to: UInt8.self)[(359-y)*2560+x*4+3] }
    for mode in Beam.allCases {
        c.clear(CGRect(x:0,y:0,width:640,height:360))
        Light.maximum.draw(c,in:CGSize(width:640,height:360),mode:mode,hole:CGPoint(x:320,y:350),radius:100)
        precondition(alpha(320,350) == 0)
        precondition(alpha(210,350) == (mode == .sides ? 0 : 255))
        precondition(alpha(5,180) == (mode == .top ? 0 : 255))
        precondition(alpha(320,180) == (mode == .softbox ? 255 : 0))
        if mode == .frame { precondition(alpha(400,350) > 0 && alpha(400,350) < 255) }
    }
    s.prefs = Preferences()
    s.prefs.validate(s.ids)
    s.keyOK = Array(repeating: true, count:4)
    for ru in [true,false] {
        s.prefs.russian = ru
        let actual = s.outputs
        for scene in 0...8 {
            if scene == 3 {
                s.outputs = [(id:"1",name:"Built-in Retina Display"),(id:"2",name:"LG ULTRAGEAR")]
                s.prefs = restored
                s.prefs.russian = ru
            }
            if scene == 4 { s.prefs.edit = "2" }
            s.settings = scene == 1 || scene == 2 || scene >= 5
            s.tab = scene >= 7 ? 3 : (scene == 2 ? 1 : (scene == 6 ? 2 : 0))
            if scene >= 7 {
                s.inspected=scene == 7 ? "2" : "1"
                s.levels=["2":.raised(45,9),"1":.unavailable]
            }
            s.update = scene == 2 ? latest : nil
            snapshot(s.panel.contentView!, "\(ru ? "ru" : "en")-\(scene)")
        }
        s.outputs = actual
        s.prefs = Preferences()
        s.prefs.validate(s.ids)
    }
    print("Softbeam \(Release.current): macOS checks passed")
}
