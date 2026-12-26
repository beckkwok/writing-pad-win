using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using WritingPad.Core.Editing;

namespace WritingPad.Core.Recognition;

public static class RecognitionSourceRevision
{
    public static string Compute(EditablePageDocument document)
    {
        var builder = new StringBuilder();
        foreach (var layer in document.Layers
                     .OrderBy(layer => layer.SortOrder)
                     .ThenBy(layer => layer.Id, StringComparer.Ordinal))
        {
            builder.Append("L|")
                .Append(layer.Id)
                .Append('|')
                .Append(layer.IsVisible ? '1' : '0')
                .Append('|')
                .Append(layer.SortOrder.ToString(CultureInfo.InvariantCulture))
                .Append('\n');

            foreach (var stroke in layer.Strokes)
            {
                builder.Append("S|")
                    .Append(stroke.Id)
                    .Append('\n');
                foreach (var point in stroke.Points)
                {
                    builder.Append(point.X.ToString(CultureInfo.InvariantCulture))
                        .Append(',')
                        .Append(point.Y.ToString(CultureInfo.InvariantCulture))
                        .Append(',')
                        .Append(point.Pressure.ToString(CultureInfo.InvariantCulture))
                        .Append(',')
                        .Append(((int)point.Phase).ToString(CultureInfo.InvariantCulture))
                        .Append(';');
                }

                builder.Append('\n');
            }
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))
            .ToLowerInvariant();
    }
}
