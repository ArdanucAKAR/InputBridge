using System.Drawing;
using System.Globalization;

namespace InputBridge.Windows;

/// <summary>
/// One subpath as GDI+ wants it for <c>GraphicsPath.AddBeziers</c>: a start point followed by three points per cubic
/// (two controls, then the end). Lines and arcs are already turned into cubics.
/// </summary>
public sealed record SvgFigure(PointF[] Points, bool Closed);

/// <summary>Reads SVG path data (the <c>d</c> attribute): every command, absolute and relative.</summary>
public static class SvgPath
{
    public static IReadOnlyList<SvgFigure> Parse(string data)
    {
        var reader = new Reader(data);
        var figures = new List<SvgFigure>();
        List<PointF>? points = null;
        PointF current = default, start = default;
        PointF? cubicControl = null, quadraticControl = null;
        var command = '\0';
        var moved = false;

        void Flush(bool closed)
        {
            if (points is { Count: > 1 }) figures.Add(new SvgFigure([.. points], closed));
            points = null;
        }

        List<PointF> Open() => points ??= [current];

        void CubicTo(PointF c1, PointF c2, PointF end)
        {
            Open().AddRange([c1, c2, end]);
            current = end;
        }

        void LineTo(PointF end) => CubicTo(Lerp(current, end, 1f / 3), Lerp(current, end, 2f / 3), end);

        while (reader.SkipSeparators())
        {
            if (reader.TryCommand(out var next)) command = next;
            else if (command is '\0' or 'z' or 'Z') throw new FormatException($"Expected a command at {reader.Position} in \"{data}\".");
            if (!moved && command is not ('M' or 'm'))
                throw new FormatException($"Path data must start with a move: \"{data}\".");
            moved = true;

            var relative = char.IsLower(command);
            var origin = relative ? current : PointF.Empty;
            PointF? nextCubic = null, nextQuadratic = null;

            switch (char.ToUpperInvariant(command))
            {
                case 'M':
                    Flush(closed: false);
                    current = start = Offset(origin, reader.Point());
                    points = [current];
                    // Further coordinate pairs after a move are lines.
                    command = relative ? 'l' : 'L';
                    break;
                case 'L':
                    LineTo(Offset(origin, reader.Point()));
                    break;
                case 'H':
                    LineTo(new PointF(origin.X + reader.Number(), current.Y));
                    break;
                case 'V':
                    LineTo(new PointF(current.X, origin.Y + reader.Number()));
                    break;
                case 'C':
                {
                    var c1 = Offset(origin, reader.Point());
                    var c2 = Offset(origin, reader.Point());
                    CubicTo(c1, c2, Offset(origin, reader.Point()));
                    nextCubic = c2;
                    break;
                }
                case 'S':
                {
                    var c1 = cubicControl is { } previous ? Reflect(previous, current) : current;
                    var c2 = Offset(origin, reader.Point());
                    CubicTo(c1, c2, Offset(origin, reader.Point()));
                    nextCubic = c2;
                    break;
                }
                case 'Q':
                {
                    var control = Offset(origin, reader.Point());
                    QuadraticTo(control, Offset(origin, reader.Point()));
                    nextQuadratic = control;
                    break;
                }
                case 'T':
                {
                    var control = quadraticControl is { } previous ? Reflect(previous, current) : current;
                    QuadraticTo(control, Offset(origin, reader.Point()));
                    nextQuadratic = control;
                    break;
                }
                case 'A':
                {
                    var rx = reader.Number();
                    var ry = reader.Number();
                    var rotation = reader.Number();
                    var large = reader.Flag();
                    var sweep = reader.Flag();
                    ArcTo(rx, ry, rotation, large, sweep, Offset(origin, reader.Point()));
                    break;
                }
                case 'Z':
                    Open();
                    Flush(closed: true);
                    current = start;
                    break;
                default:
                    throw new FormatException($"Unknown command '{command}' in \"{data}\".");
            }

            cubicControl = nextCubic;
            quadraticControl = nextQuadratic;
        }

        if (command == '\0') throw new FormatException("Empty path data.");
        Flush(closed: false);
        return figures;

        void QuadraticTo(PointF control, PointF end) =>
            CubicTo(Lerp(current, control, 2f / 3), Lerp(end, control, 2f / 3), end);

        // SVG 1.1 appendix F.6.5: from end points to centre, then at most a quarter turn per cubic.
        void ArcTo(double rx, double ry, double rotation, bool large, bool sweep, PointF end)
        {
            if (current == end) return;
            rx = Math.Abs(rx);
            ry = Math.Abs(ry);
            if (rx == 0 || ry == 0)
            {
                LineTo(end);
                return;
            }

            var phi = rotation * Math.PI / 180;
            double cos = Math.Cos(phi), sin = Math.Sin(phi);
            double dx = (current.X - end.X) / 2.0, dy = (current.Y - end.Y) / 2.0;
            double x1 = cos * dx + sin * dy, y1 = -sin * dx + cos * dy;

            var lambda = x1 * x1 / (rx * rx) + y1 * y1 / (ry * ry);
            if (lambda > 1)
            {
                rx *= Math.Sqrt(lambda);
                ry *= Math.Sqrt(lambda);
            }

            double rx2 = rx * rx, ry2 = ry * ry;
            var numerator = rx2 * ry2 - rx2 * y1 * y1 - ry2 * x1 * x1;
            var denominator = rx2 * y1 * y1 + ry2 * x1 * x1;
            var coefficient = Math.Sqrt(Math.Max(0, numerator / denominator)) * (large == sweep ? -1 : 1);
            double cxPrime = coefficient * rx * y1 / ry, cyPrime = -coefficient * ry * x1 / rx;
            var cx = cos * cxPrime - sin * cyPrime + (current.X + end.X) / 2.0;
            var cy = sin * cxPrime + cos * cyPrime + (current.Y + end.Y) / 2.0;

            var theta = Math.Atan2((y1 - cyPrime) / ry, (x1 - cxPrime) / rx);
            var delta = Math.Atan2((-y1 - cyPrime) / ry, (-x1 - cxPrime) / rx) - theta;
            if (sweep && delta < 0) delta += 2 * Math.PI;
            else if (!sweep && delta > 0) delta -= 2 * Math.PI;

            var segments = Math.Max(1, (int)Math.Ceiling(Math.Abs(delta) / (Math.PI / 2) - 1e-9));
            var step = delta / segments;
            var k = 4.0 / 3 * Math.Tan(step / 4);

            PointF At(double t) => new(
                (float)(cx + rx * Math.Cos(t) * cos - ry * Math.Sin(t) * sin),
                (float)(cy + rx * Math.Cos(t) * sin + ry * Math.Sin(t) * cos));

            PointF Tangent(double t, double scale) => new(
                (float)(scale * (-rx * Math.Sin(t) * cos - ry * Math.Cos(t) * sin)),
                (float)(scale * (-rx * Math.Sin(t) * sin + ry * Math.Cos(t) * cos)));

            for (var i = 0; i < segments; i++)
            {
                var t1 = theta + i * step;
                var t2 = t1 + step;
                var from = current;
                var to = i == segments - 1 ? end : At(t2);
                var d1 = Tangent(t1, k);
                var d2 = Tangent(t2, k);
                CubicTo(new PointF(from.X + d1.X, from.Y + d1.Y), new PointF(to.X - d2.X, to.Y - d2.Y), to);
            }
        }
    }

    private static PointF Offset(PointF origin, PointF point) => new(origin.X + point.X, origin.Y + point.Y);

    private static PointF Reflect(PointF control, PointF about) => new(2 * about.X - control.X, 2 * about.Y - control.Y);

    private static PointF Lerp(PointF a, PointF b, float t) => new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    private sealed class Reader(string data)
    {
        public int Position { get; private set; }

        /// <summary>Skips whitespace and commas; false at the end of the data.</summary>
        public bool SkipSeparators()
        {
            while (Position < data.Length && (char.IsWhiteSpace(data[Position]) || data[Position] == ',')) Position++;
            return Position < data.Length;
        }

        public bool TryCommand(out char command)
        {
            command = data[Position];
            if (!char.IsLetter(command) || command is 'e' or 'E') return false;
            Position++;
            return true;
        }

        public PointF Point() => new(Number(), Number());

        public float Number()
        {
            SkipSeparators();
            var begin = Position;
            if (Position < data.Length && data[Position] is '+' or '-') Position++;
            var digits = SkipDigits();
            if (Position < data.Length && data[Position] == '.')
            {
                Position++;
                digits += SkipDigits();
            }

            if (digits == 0) throw new FormatException($"Expected a number at {begin} in \"{data}\".");
            if (Position < data.Length && data[Position] is 'e' or 'E')
            {
                Position++;
                if (Position < data.Length && data[Position] is '+' or '-') Position++;
                if (SkipDigits() == 0) throw new FormatException($"Bad exponent at {begin} in \"{data}\".");
            }

            return float.Parse(data.AsSpan(begin, Position - begin), NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        /// <summary>An arc flag is a single 0 or 1 and may run straight into the next number.</summary>
        public bool Flag()
        {
            SkipSeparators();
            if (Position >= data.Length || data[Position] is not ('0' or '1'))
                throw new FormatException($"Expected an arc flag at {Position} in \"{data}\".");
            return data[Position++] == '1';
        }

        private int SkipDigits()
        {
            var begin = Position;
            while (Position < data.Length && char.IsAsciiDigit(data[Position])) Position++;
            return Position - begin;
        }
    }
}
