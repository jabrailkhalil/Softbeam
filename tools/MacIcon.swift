import AppKit
for size in [16,32,128,256,512] {
    for scale in [1,2] {
        let n = size * scale
        let image = NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:n,pixelsHigh:n,bitsPerSample:8,
                                      samplesPerPixel:4,hasAlpha:true,isPlanar:false,colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
        let context = NSGraphicsContext(bitmapImageRep:image)!
        NSGraphicsContext.current = context
        let c = context.cgContext
        c.scaleBy(x:CGFloat(n)/76,y:CGFloat(n)/76)
        c.translateBy(x:6,y:70)
        c.scaleBy(x:1,y:-1)
        let path = CGPath(roundedRect:CGRect(x:1,y:1,width:62,height:62),cornerWidth:15,cornerHeight:15,transform:nil)
        c.addPath(path)
        c.clip()
        let ramp = CGGradient(colorSpace:CGColorSpaceCreateDeviceRGB(),colorComponents:[1,0.92,0.60,1,1,0.57,0.27,1],locations:[0,1],count:2)!
        c.drawLinearGradient(ramp,start:CGPoint(x:17,y:-8),end:CGPoint(x:47,y:72),options:[])
        let ink = CGColor(red:0.13,green:0.11,blue:0.12,alpha:1)
        c.setStrokeColor(ink)
        c.setFillColor(ink)
        c.setLineCap(.round)
        c.setLineWidth(4.7)
        c.addArc(center: CGPoint(x:32,y:38),radius:13,startAngle:.pi,endAngle:2 * .pi,clockwise:false)
        c.fillPath()
        for i in -2...2 {
            let a = CGFloat(i) * .pi / 4.8
            c.move(to:CGPoint(x:32+19*sin(a),y:38-19*cos(a)))
            c.addLine(to:CGPoint(x:32+24*sin(a),y:38-24*cos(a)))
        }
        c.move(to:CGPoint(x:16,y:45))
        c.addLine(to:CGPoint(x:48,y:45))
        c.strokePath()
        NSGraphicsContext.current = nil
        let pathName = "obj/Softbeam.iconset/icon_\(size)x\(size)\(scale == 2 ? "@2x" : "").png"
        try image.representation(using:.png,properties:[:])!.write(to:URL(fileURLWithPath:pathName))
    }
}
