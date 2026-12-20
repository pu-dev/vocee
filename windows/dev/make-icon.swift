// Draws the Vocee app icon (white microphone on a blue rounded square, the same
// shape as the tray icon) and writes it as a multi-size .ico. macOS only.
//   swift dev/make-icon.swift Vocee.ico
import AppKit

let sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256]

func png(size: Int) -> Data {
  let s = CGFloat(size)
  let rep = NSBitmapImageRep(
    bitmapDataPlanes: nil, pixelsWide: size, pixelsHigh: size, bitsPerSample: 8,
    samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB,
    bytesPerRow: 0, bitsPerPixel: 0)!
  NSGraphicsContext.saveGraphicsState()
  NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
  let ctx = NSGraphicsContext.current!.cgContext

  // Background: rounded square with a subtle vertical gradient.
  let inset = s * 0.04
  let bg = CGRect(x: inset, y: inset, width: s - 2 * inset, height: s - 2 * inset)
  ctx.addPath(CGPath(roundedRect: bg, cornerWidth: s * 0.22, cornerHeight: s * 0.22, transform: nil))
  ctx.clip()
  let colors = [
    NSColor(srgbRed: 0.30, green: 0.52, blue: 1.00, alpha: 1).cgColor,
    NSColor(srgbRed: 0.13, green: 0.33, blue: 0.86, alpha: 1).cgColor,
  ] as CFArray
  let gradient = CGGradient(colorsSpace: CGColorSpaceCreateDeviceRGB(), colors: colors, locations: [0, 1])!
  ctx.drawLinearGradient(gradient, start: CGPoint(x: 0, y: s), end: CGPoint(x: 0, y: 0), options: [])
  ctx.resetClip()

  // Microphone, drawn on the tray icon's 32-unit grid (y grows downward there).
  let unit = s * 0.62 / 32
  ctx.translateBy(x: (s - 32 * unit) / 2, y: s - (s - 32 * unit) / 2)
  ctx.scaleBy(x: unit, y: -unit)
  ctx.setFillColor(.white)
  ctx.setStrokeColor(.white)
  ctx.setLineWidth(2.8)
  ctx.setLineCap(.round)
  ctx.addPath(CGPath(roundedRect: CGRect(x: 11, y: 2, width: 10, height: 18), cornerWidth: 5, cornerHeight: 5, transform: nil))
  ctx.fillPath()
  ctx.addArc(center: CGPoint(x: 16, y: 16), radius: 9.5, startAngle: 0, endAngle: .pi, clockwise: false)
  ctx.strokePath()
  ctx.move(to: CGPoint(x: 16, y: 25.5)); ctx.addLine(to: CGPoint(x: 16, y: 29))
  ctx.move(to: CGPoint(x: 11, y: 29.5)); ctx.addLine(to: CGPoint(x: 21, y: 29.5))
  ctx.strokePath()

  NSGraphicsContext.restoreGraphicsState()
  return rep.representation(using: .png, properties: [:])!
}

// ICO: 6-byte header, a 16-byte entry per image, then the PNG data.
var ico = Data()
func append16(_ v: Int) { ico.append(contentsOf: [UInt8(v & 0xff), UInt8(v >> 8 & 0xff)]) }
func append32(_ v: Int) { append16(v & 0xffff); append16(v >> 16) }
let images = sizes.map(png)
append16(0); append16(1); append16(sizes.count)
var offset = 6 + 16 * sizes.count
for (size, data) in zip(sizes, images) {
  ico.append(UInt8(size == 256 ? 0 : size)); ico.append(UInt8(size == 256 ? 0 : size))
  ico.append(0); ico.append(0)
  append16(1); append16(32)
  append32(data.count); append32(offset)
  offset += data.count
}
images.forEach { ico.append($0) }

let out = CommandLine.arguments.count > 1 ? CommandLine.arguments[1] : "Vocee.ico"
try! ico.write(to: URL(fileURLWithPath: out))
// Also drop a 256px preview next to it, handy for checking the look.
try! images.last!.write(to: URL(fileURLWithPath: out).deletingPathExtension().appendingPathExtension("png"))
print("Wrote \(out)")
