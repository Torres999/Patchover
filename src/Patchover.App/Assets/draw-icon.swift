import AppKit
import Foundation

let size: CGFloat = 1024
let markOnly = CommandLine.arguments.contains("--mark")
let output = CommandLine.arguments.first(where: { $0.hasSuffix(".png") }) ?? "AppIcon.png"

let image = NSImage(size: NSSize(width: size, height: size))
image.lockFocus()

NSColor.clear.setFill()
NSRect(x: 0, y: 0, width: size, height: size).fill()

// Dock icons use an 824pt body on a 1024pt canvas. The in-app mark can fill more of the square.
let margin: CGFloat = markOnly ? 24 : 100
let canvas = NSRect(x: margin, y: margin, width: size - margin * 2, height: size - margin * 2)
let background = NSBezierPath(roundedRect: canvas, xRadius: markOnly ? 220 : 185, yRadius: markOnly ? 220 : 185)
NSColor(calibratedRed: 0.145, green: 0.388, blue: 0.922, alpha: 1).setFill()
background.fill()

func card(_ rect: NSRect, fill: NSColor) {
    let path = NSBezierPath(roundedRect: rect, xRadius: canvas.width * 0.04, yRadius: canvas.width * 0.04)
    fill.setFill()
    path.fill()
}

func lines(in rect: NSRect, colors: [NSColor]) {
    let inset = rect.width * 0.16
    let barHeight = rect.height * 0.07
    let gap = rect.height * 0.12
    let widths = [rect.width * 0.62, rect.width * 0.46, rect.width * 0.54]
    for index in 0..<3 {
        let bar = NSRect(
            x: rect.minX + inset,
            y: rect.maxY - inset - barHeight - CGFloat(index) * (barHeight + gap),
            width: widths[index],
            height: barHeight
        )
        let path = NSBezierPath(roundedRect: bar, xRadius: barHeight / 2, yRadius: barHeight / 2)
        colors[index].setFill()
        path.fill()
    }
}

let cardWidth = canvas.width * 0.28
let cardHeight = canvas.height * 0.38
let gap = canvas.width * 0.16
let totalWidth = cardWidth * 2 + gap
let left = NSRect(
    x: canvas.midX - totalWidth / 2,
    y: canvas.midY - cardHeight / 2,
    width: cardWidth,
    height: cardHeight
)
let right = NSRect(
    x: left.maxX + gap,
    y: left.minY,
    width: cardWidth,
    height: cardHeight
)
card(left, fill: NSColor(calibratedWhite: 0.90, alpha: 1))
card(right, fill: NSColor.white)

let muted = NSColor(calibratedWhite: 0.62, alpha: 1)
let changed = NSColor(calibratedRed: 0.145, green: 0.388, blue: 0.922, alpha: 1)
lines(in: left, colors: [muted, muted, muted])
lines(in: right, colors: [muted, changed, muted])

let midY = canvas.midY
let stroke = canvas.width * 0.028
let arrow = NSBezierPath()
arrow.move(to: NSPoint(x: left.maxX + gap * 0.12, y: midY))
arrow.line(to: NSPoint(x: right.minX - gap * 0.28, y: midY))
arrow.lineWidth = stroke
arrow.lineCapStyle = .round
NSColor.white.setStroke()
arrow.stroke()

let head = NSBezierPath()
head.move(to: NSPoint(x: right.minX - gap * 0.52, y: midY - stroke * 1.3))
head.line(to: NSPoint(x: right.minX - gap * 0.08, y: midY))
head.line(to: NSPoint(x: right.minX - gap * 0.52, y: midY + stroke * 1.3))
head.lineWidth = stroke
head.lineCapStyle = .round
head.lineJoinStyle = .round
head.stroke()

image.unlockFocus()

guard let tiff = image.tiffRepresentation,
      let rep = NSBitmapImageRep(data: tiff),
      let png = rep.representation(using: .png, properties: [:]) else {
    fputs("failed to encode png\n", stderr)
    exit(1)
}
try png.write(to: URL(fileURLWithPath: output))
