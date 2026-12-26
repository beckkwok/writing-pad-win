using System.Globalization;
using System.Text;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad_InkSpike;

internal static class SvgOverlay
{
    private const double PageWidth = 21600;
    private const double PageHeight = 29700;
    private const double RawMaxY = 21600;

    public static string Write(
        string outDirectory,
        string pageId,
        IReadOnlyList<EditableLayerRecord> layers,
        SpikeInkResult? ink,
        SpikeOcrResult? ocr)
    {
        var path = Path.Combine(outDirectory, $"{pageId}.svg");
        var builder = new StringBuilder();
        builder.AppendLine(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" " +
            $"viewBox=\"0 0 {Format(PageWidth)} {Format(PageHeight)}\" width=\"900\" height=\"1237.5\">");
        builder.AppendLine(
            $"<rect width=\"{Format(PageWidth)}\" height=\"{Format(PageHeight)}\" fill=\"white\"/>");

        foreach (var layer in layers)
        {
            foreach (var stroke in layer.Strokes)
            {
                var points = stroke.Points
                    .Where(point => point.Phase != RecordedPointPhase.Hover)
                    .Select(point => $"{Format(RawMaxY - point.Y)},{Format(point.X)}")
                    .ToList();
                if (points.Count == 0)
                {
                    continue;
                }

                builder.AppendLine(
                    $"<polyline points=\"{string.Join(' ', points)}\" fill=\"none\" " +
                    "stroke=\"#18488c\" stroke-width=\"100\" stroke-linecap=\"round\" " +
                    "stroke-linejoin=\"round\" opacity=\"0.55\"/>");
            }
        }

        if (ink is not null)
        {
            foreach (var line in ink.Lines)
            {
                AppendBox(builder, line.Bounds, "#d32f2f", 120);
                var fontSize = Math.Max(220, line.Bounds.Height * 0.75);
                builder.AppendLine(
                    $"<text x=\"{Format(line.Bounds.X + 100)}\" " +
                    $"y=\"{Format(line.Bounds.Y + Math.Max(250, line.Bounds.Height * 0.8))}\" " +
                    $"font-family=\"Segoe UI, sans-serif\" font-size=\"{Format(fontSize)}\" " +
                    $"fill=\"#b00020\">{Escape(line.Text)}</text>");
            }

            foreach (var shape in ink.Shapes)
            {
                AppendBox(builder, shape.Bounds, "#2e7d32", 120);
                builder.AppendLine(
                    $"<text x=\"{Format(shape.Bounds.X + 100)}\" " +
                    $"y=\"{Format(shape.Bounds.Y + shape.Bounds.Height + 180)}\" " +
                    $"font-family=\"Segoe UI, sans-serif\" font-size=\"300\" " +
                    $"fill=\"#2e7d32\">{Escape(shape.DrawingKind)}</text>");
            }
        }

        if (ocr is not null)
        {
            foreach (var line in ocr.Lines)
            {
                foreach (var word in line.Words)
                {
                    AppendBox(builder, word.Bounds, "#ef6c00", 50, "stroke-dasharray=\"80 50\"");
                }
            }
        }

        builder.AppendLine("</svg>");
        File.WriteAllText(path, builder.ToString());
        return path;
    }

    private static void AppendBox(
        StringBuilder builder,
        PointInfo bounds,
        string color,
        int strokeWidth,
        string extra = "")
    {
        builder.AppendLine(
            $"<rect x=\"{Format(bounds.X)}\" y=\"{Format(bounds.Y)}\" " +
            $"width=\"{Format(bounds.Width)}\" height=\"{Format(bounds.Height)}\" " +
            $"fill=\"none\" stroke=\"{color}\" stroke-width=\"{strokeWidth}\" {extra}/>");
    }

    private static string Format(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    private static string Escape(string text)
    {
        return System.Security.SecurityElement.Escape(text) ?? string.Empty;
    }
}
