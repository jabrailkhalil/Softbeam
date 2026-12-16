import AppKit

enum Beam: Int, Codable, CaseIterable {
    case frame, top, sides, softbox
}

struct Light: Codable, Equatable {
    var brightness = 92
    var kelvin = 5600
    var width = 16
    var softness = 35
    static let maximum = Light(brightness: 100, kelvin: 6500, width: 24, softness: 12)

    var color: NSColor {
        let stops: [(Int, CGFloat, CGFloat, CGFloat)] = [
            (2500,255,154,73), (3200,255,184,122), (4000,255,207,166), (4800,255,225,199),
            (5600,255,240,225), (6500,255,255,255), (7500,228,239,255), (8500,210,228,255)
        ]
        let i = stops.indices.dropFirst().first { stops[$0].0 >= kelvin } ?? stops.count - 1
        let a = stops[i - 1], b = stops[i]
        let t = min(1, max(0, CGFloat(kelvin - a.0) / CGFloat(b.0 - a.0)))
        func mix(_ x: CGFloat, _ y: CGFloat) -> CGFloat { (x + (y - x) * t) / 255 }
        return NSColor(srgbRed: mix(a.1,b.1), green: mix(a.2,b.2), blue: mix(a.3,b.3), alpha: 1)
    }

    // Shared by the preview, full-size layers and pixel tests. Origin at bottom left.
    func draw(_ c: CGContext, in size: CGSize, mode: Beam, hole: CGPoint?, radius: CGFloat) {
        let w = size.width, h = size.height
        guard w > 0 && h > 0 else { return }
        let base = color, opacity = CGFloat(brightness) / 100
        let d = max(1, (min(w,h) * CGFloat(width) / 100).rounded())
        let f = CGFloat(softness) / 100
        let space = CGColorSpace(name: CGColorSpace.sRGB)!
        let colors = [1.0, 1, 0.84, 0.16, 0].map { base.withAlphaComponent(opacity * CGFloat($0)).cgColor }
        c.saveGState()
        defer { c.restoreGState() }
        c.setFillColor(colors[0])
        c.setShouldAntialias(false)
        let gradient = f == 0 ? nil : CGGradient(colorsSpace: space, colors: colors as CFArray,
            locations: [0, 1-f, 1-f*0.70, 1-f*0.30, 1])
        func band(_ points: [(CGFloat,CGFloat)], _ start: CGPoint, _ end: CGPoint) {
            c.saveGState()
            c.beginPath()
            c.addLines(between: points.map { CGPoint(x: $0.0, y: $0.1) })
            c.closePath()
            if let g = gradient {
                c.clip()
                c.drawLinearGradient(g, start: start, end: end, options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
            } else { c.fillPath() }
            c.restoreGState()
        }
        let x = mode == .frame ? d : 0
        if mode == .frame || mode == .top {
            band([(0,h),(w,h),(w-x,h-d),(x,h-d)], CGPoint(x: 0,y: h), CGPoint(x: 0,y: h-d))
        }
        if mode == .frame {
            band([(0,0),(w,0),(w-d,d),(d,d)], .zero, CGPoint(x: 0,y: d))
        }
        if mode == .frame || mode == .sides {
            band([(0,0),(0,h),(d,h-x),(d,x)], .zero, CGPoint(x: d,y: 0))
            band([(w,0),(w,h),(w-d,h-x),(w-d,x)], CGPoint(x: w,y: 0), CGPoint(x: w-d,y: 0))
        }
        if mode == .softbox { c.fill(CGRect(origin: .zero, size: size)) }
        if let p = hole {
            let fade = CGGradient(colorsSpace: space, colors: [NSColor.white.cgColor,
                NSColor.white.cgColor, NSColor.clear.cgColor] as CFArray, locations: [0,0.65,1])!
            c.setBlendMode(.destinationOut)
            c.drawRadialGradient(fade, startCenter: p, startRadius: 0, endCenter: p, endRadius: radius, options: [])
        }
    }
}

final class BeamView: NSView {
    var shade = 0 { didSet { if oldValue != shade { needsDisplay = true } } }
    var light = Light()
    var mode: Beam = .frame
    var radius: CGFloat = 110
    var pointer: CGPoint?
    override var isOpaque: Bool { false }
    override func draw(_ dirtyRect: NSRect) {
        guard let context = NSGraphicsContext.current?.cgContext else { return }
        context.clear(dirtyRect)
        light.draw(context, in: bounds.size, mode: mode, hole: pointer, radius: radius)
        if shade > 0 && mode != .softbox {
            context.saveGState()
            context.setBlendMode(.destinationOver)
            context.setFillColor(gray:0,alpha:CGFloat(min(70,shade))/100)
            context.fill(dirtyRect)
            context.restoreGState()
        }
    }
    func follow(_ point: CGPoint?) {
        guard point != pointer else { return }
        for p in [pointer, point].compactMap({ $0 }) {
            setNeedsDisplay(CGRect(origin: p, size: .zero).insetBy(dx: -radius-2, dy: -radius-2))
        }
        pointer = point
    }
}

extension NSScreen {
    var beamID: String {
        let key = NSDeviceDescriptionKey("NSScreenNumber")
        guard let id = (deviceDescription[key] as? NSNumber)?.uint32Value else { return localizedName }
        if let uuid = CGDisplayCreateUUIDFromDisplayID(id)?.takeRetainedValue() {
            return CFUUIDCreateString(nil,uuid) as String
        }
        return String(id)
    }
}

final class LightLayer: NSPanel {
    let beam = BeamView()
    init(area: NSRect) {
        super.init(contentRect: area, styleMask: [.borderless, .nonactivatingPanel], backing: .buffered, defer: false)
        backgroundColor = .clear
        isOpaque = false
        hasShadow = false
        hidesOnDeactivate = false
        ignoresMouseEvents = true
        isReleasedWhenClosed = false
        level = .floating
        collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle, .stationary]
        animationBehavior = .none
        contentView = beam
        setFrame(area, display: true)
    }
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
    override func constrainFrameRect(_ frameRect: NSRect, to screen: NSScreen?) -> NSRect { frameRect }
    func follow(_ p: CGPoint?) {
        guard let p = p, frame.insetBy(dx: -beam.radius, dy: -beam.radius).contains(p) else {
            beam.follow(nil)
            return
        }
        let x = p.x - frame.minX, y = p.y - frame.minY
        let reach = min(frame.width, frame.height) * CGFloat(beam.light.width) / 100 + beam.radius + 1
        let nearSides = min(x, frame.width-x) < reach
        let nearTop = frame.height-y < reach
        let hit = beam.mode == .softbox || (beam.mode == .frame && (nearSides || nearTop || y < reach))
            || (beam.mode == .sides && nearSides) || (beam.mode == .top && nearTop)
        beam.follow(hit ? CGPoint(x: x, y: y) : nil)
    }
}
