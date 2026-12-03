using System.Globalization;
using System.Text;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad.Core.Export;

public static class SvgExporter
{
    public const int Width = 21600;
    public const int Height = 29700;

    public static string Export(IReadOnlyList<EditableStroke> strokes)
    {
        var builder = new StringBuilder();
        builder.AppendLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\">"));
        builder.AppendLine(
            string.Create(
                CultureInfo.InvariantCulture,
                $"<rect width=\"{Width}\" height=\"{Height}\" fill=\"#ffffff\"/>"));
        builder.AppendLine(
            "<g fill=\"none\" stroke=\"#18488c\" stroke-width=\"2\" stroke-linecap=\"round\" stroke-linejoin=\"round\">");

        foreach (var stroke in strokes)
        {
            var path = BuildPath(stroke);
            if (path is not null)
            {
                builder.AppendLine(path);
            }
        }

        builder.AppendLine("</g>");
        builder.AppendLine("</svg>");
        return builder.ToString();
    }

    private static string? BuildPath(EditableStroke stroke)
    {
        var builder = new StringBuilder();
        var hasPoint = false;
        foreach (var point in stroke.Points)
        {
            if (point.Phase == RecordedPointPhase.Hover)
            {
                continue;
            }

            var x = Width - point.Y;
            var y = point.X;
            var command = hasPoint ? "L" : "M";
            builder.Append(
                string.Create(
                    CultureInfo.InvariantCulture,
                    $"{command}{x} {y} "));
            hasPoint = true;
        }

        if (!hasPoint)
        {
            return null;
        }

        return $"<path d=\"{builder.ToString().TrimEnd()}\"/>";
    }
}
