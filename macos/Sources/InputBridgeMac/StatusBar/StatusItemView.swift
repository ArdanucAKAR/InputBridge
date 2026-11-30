import AppKit

/// The content of the InputBridge menu bar item: the colour app icon at the far left, then one entry per battery,
/// each an SF Symbol beside its percentage on one line: `⌨ 82%`, `🎧 L 90%`, `▭ 60% ⚡`.
///
/// Colours are `.labelColor` (or `.systemRed` when low), resolved against the view's effective appearance. Inside
/// the status bar button that follows the menu bar itself, so the entries stay readable on a light menu bar over a
/// dark wallpaper and the other way round.
final class StatusItemView: NSView {
    var icon = NSImage() {
        didSet { contentChanged() }
    }

    var columns: [MenuBarColumn] = [] {
        didSet { contentChanged() }
    }

    private enum Metrics {
        static let iconSize: CGFloat = 18
        /// Before every entry: after the icon, or after the previous entry.
        static let entrySpacing: CGFloat = 8
        /// The device symbol is as tall as the percentage beside it.
        static let symbolPointSize: CGFloat = 13
        static let boltPointSize: CGFloat = 10
        /// Between the symbol (and its earbud letter) and the percentage.
        static let symbolSpacing: CGFloat = 3
        /// Between the symbol and the earbud letter, and between the percentage and the charging bolt.
        static let tightSpacing: CGFloat = 1
        static var labelFont: NSFont { NSFont.systemFont(ofSize: 9, weight: .bold) }
        /// The entries sit this much above the button's centre, on the line of the clock and the other status items'
        /// text, which macOS centres optically rather than geometrically.
        static let raise: CGFloat = 1
        static var font: NSFont { NSFont.monospacedDigitSystemFont(ofSize: 13, weight: .medium) }
    }

    /// One entry, measured and ready to draw: its parts from left to right with the space before each.
    private struct EntryLayout {
        enum Part {
            case image(NSImage)
            case text(NSAttributedString, font: NSFont)

            var width: CGFloat {
                switch self {
                case .image(let image): return image.size.width
                case .text(let text, _): return ceil(text.size().width)
                }
            }
        }

        let parts: [(spaceBefore: CGFloat, part: Part)]

        var width: CGFloat { ceil(parts.reduce(0) { $0 + $1.spaceBefore + $1.part.width }) }
    }

    override var intrinsicContentSize: NSSize {
        let widths = columns.map { measure($0, color: .labelColor).width }
        let width = Metrics.iconSize + widths.reduce(0) { $0 + Metrics.entrySpacing + $1 }
        return NSSize(width: width, height: NSView.noIntrinsicMetric)
    }

    /// Clicks go to the status bar button underneath, which opens the panel.
    override func hitTest(_ point: NSPoint) -> NSView? { nil }

    override func viewDidChangeEffectiveAppearance() {
        super.viewDidChangeEffectiveAppearance()
        needsDisplay = true
    }

    override func viewDidChangeBackingProperties() {
        super.viewDidChangeBackingProperties()
        needsDisplay = true
    }

    override func draw(_ dirtyRect: NSRect) {
        let iconRect = NSRect(
            x: 0, y: aligned((bounds.height - Metrics.iconSize) / 2),
            width: Metrics.iconSize, height: Metrics.iconSize)
        icon.draw(in: iconRect, from: .zero, operation: .sourceOver, fraction: 1)

        guard !columns.isEmpty else { return }
        // Resolve the dynamic colours against the menu bar's appearance, not the app's.
        effectiveAppearance.performAsCurrentDrawingAppearance {
            drawEntries()
        }
    }

    // MARK: Drawing

    private func drawEntries() {
        let font = Metrics.font
        let baseline = aligned((bounds.height - font.capHeight) / 2 + Metrics.raise)
        // Symbols and letters are centred on the percentage's capitals.
        let midY = baseline + font.capHeight / 2

        var x = Metrics.iconSize
        for column in columns {
            x += Metrics.entrySpacing
            for (spaceBefore, part) in measure(column, color: Self.resolved(Self.color(for: column.tone))).parts {
                x += spaceBefore
                switch part {
                case .image(let image):
                    let rect = NSRect(
                        x: aligned(x), y: aligned(midY - image.size.height / 2),
                        width: image.size.width, height: image.size.height)
                    image.draw(in: rect, from: .zero, operation: .sourceOver, fraction: 1)
                case .text(let text, let textFont):
                    // Without `.usesLineFragmentOrigin` the rectangle's origin is the baseline of the single line.
                    let y = aligned(midY - textFont.capHeight / 2)
                    text.draw(
                        with: NSRect(x: aligned(x), y: y, width: part.width, height: textFont.capHeight), options: [])
                }
                x += part.width
            }
        }
    }

    private func measure(_ column: MenuBarColumn, color: NSColor) -> EntryLayout {
        var parts: [(CGFloat, EntryLayout.Part)] = []
        if let symbol = Self.symbol(column.symbol, pointSize: Metrics.symbolPointSize, color: color) {
            parts.append((0, .image(symbol)))
        }
        if let label = column.label {
            let font = Metrics.labelFont
            let text = NSAttributedString(string: label, attributes: [.font: font, .foregroundColor: color])
            parts.append((parts.isEmpty ? 0 : Metrics.tightSpacing, .text(text, font: font)))
        }
        let font = Metrics.font
        let text = NSAttributedString(string: column.text, attributes: [.font: font, .foregroundColor: color])
        parts.append((parts.isEmpty ? 0 : Metrics.symbolSpacing, .text(text, font: font)))
        if column.tone == .charging,
           let bolt = Self.symbol("bolt.fill", pointSize: Metrics.boltPointSize, color: color) {
            parts.append((Metrics.tightSpacing, .image(bolt)))
        }
        return EntryLayout(parts: parts)
    }

    private func contentChanged() {
        invalidateIntrinsicContentSize()
        needsDisplay = true
    }

    /// Rounds to the nearest device pixel so the glyphs stay sharp.
    private func aligned(_ value: CGFloat) -> CGFloat {
        let scale = window?.backingScaleFactor ?? 2
        return (value * scale).rounded() / scale
    }

    private static func color(for tone: MenuBarColumn.Tone) -> NSColor {
        switch tone {
        case .normal, .charging: return .labelColor
        case .low: return .systemRed
        }
    }

    /// The colour as the current drawing appearance shows it, so symbol images get a fixed palette colour.
    private static func resolved(_ color: NSColor) -> NSColor {
        color.usingColorSpace(.sRGB) ?? color
    }

    private static func symbol(_ name: String, pointSize: CGFloat, color: NSColor) -> NSImage? {
        guard !name.isEmpty else { return nil }
        let image = NSImage(systemSymbolName: name, accessibilityDescription: nil)
            ?? MenuBarColumns.fallbackSymbols[name].flatMap { NSImage(systemSymbolName: $0, accessibilityDescription: nil) }
        let configuration = NSImage.SymbolConfiguration(pointSize: pointSize, weight: .medium)
            .applying(NSImage.SymbolConfiguration(paletteColors: [color]))
        return image?.withSymbolConfiguration(configuration)
    }
}
