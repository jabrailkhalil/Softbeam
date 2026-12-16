import AppKit
import SwiftUI

func checkMac(_ s: Studio) {
    var p = Preferences()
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
    precondition(s.panel.isVisible)
    s.prefs.change(s.ids) { $0.light.brightness = 1 }
    s.command(0)
    precondition(s.active && s.layers[screen.beamID]?.frame == screen.visibleFrame)
    precondition(s.layers[screen.beamID]?.ignoresMouseEvents == true)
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
        for scene in 0...5 {
            if scene == 3 {
                s.outputs = [(id:"1",name:"Primary"),(id:"2",name:"Secondary")]
                s.prefs = restored
                s.prefs.russian = ru
            }
            if scene == 4 { s.prefs.edit = "2" }
            s.settings = scene == 1 || scene == 2 || scene == 5
            s.tab = scene == 2 ? 1 : 0
            s.update = scene == 2 ? latest : nil
            let host = s.panel.contentView!
            host.layoutSubtreeIfNeeded()
            RunLoop.main.run(until:Date().addingTimeInterval(0.12))
            let image = host.bitmapImageRepForCachingDisplay(in:host.bounds)!
            host.cacheDisplay(in:host.bounds,to:image)
            let data = image.representation(using:.png,properties:[:])!
            try! data.write(to: URL(fileURLWithPath:"obj/mac-\(ru ? "ru" : "en")-\(scene).png"))
        }
        s.outputs = actual
        s.prefs = Preferences()
        s.prefs.validate(s.ids)
    }
    print("Softbeam \(Release.current): macOS checks passed")
}
