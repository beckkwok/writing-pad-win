using System.Diagnostics;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad_InkSpike;

internal static class OcrSpikeRunner
{
    private const double PageWidth = 21600;
    private const double PageHeight = 29700;
    private const double RawMaxY = 21600;

    public static SpikeOcrResult Run(IReadOnlyList<EditableLayerRecord> layers, SpikeOptions options)
    {
        var result = new SpikeOcrResult();
        var available = OcrEngine.AvailableRecognizerLanguages.ToList();
        var language = !string.IsNullOrWhiteSpace(options.OcrLanguage)
            ? available.FirstOrDefault(item => item.LanguageTag.Equals(options.OcrLanguage, StringComparison.OrdinalIgnoreCase))
            : available.FirstOrDefault();
        var engine = language is not null
            ? OcrEngine.TryCreateFromLanguage(language)
            : OcrEngine.TryCreateFromUserProfileLanguages();

        if (engine is null)
        {
            result.Error = string.IsNullOrWhiteSpace(options.OcrLanguage)
                ? "No OCR engine available for user profile languages."
                : $"No OCR engine available for language '{options.OcrLanguage}'. " +
                  $"Available: {string.Join(", ", available.Select(item => item.LanguageTag))}";
            return result;
        }

        result.Language = engine.RecognizerLanguage.LanguageTag;
        var width = Math.Min(options.OcrWidth, (int)OcrEngine.MaxImageDimension);
        var scale = width / PageWidth;
        var height = Math.Min((int)Math.Round(PageHeight * scale), (int)OcrEngine.MaxImageDimension);
        width = Math.Min((int)Math.Round(height / (PageHeight / PageWidth)), (int)OcrEngine.MaxImageDimension);
        result.ImageWidth = width;
        result.ImageHeight = height;

        var renderWatch = Stopwatch.StartNew();
        var pixels = RenderPagePixels(layers, width, height, options);
        renderWatch.Stop();
        result.RenderMilliseconds = renderWatch.Elapsed.TotalMilliseconds;

        using var writer = new DataWriter();
        writer.WriteBytes(pixels);
        var buffer = writer.DetachBuffer();
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(
            buffer,
            BitmapPixelFormat.Bgra8,
            width,
            height,
            BitmapAlphaMode.Premultiplied);

        var ocrWatch = Stopwatch.StartNew();
        var ocrResult = engine.RecognizeAsync(bitmap).AsTask().GetAwaiter().GetResult();
        ocrWatch.Stop();
        result.RecognitionMilliseconds = ocrWatch.Elapsed.TotalMilliseconds;
        result.TextAngle = ocrResult.TextAngle;
        result.Text = ocrResult.Text;
        var inverseScaleX = PageWidth / width;
        var inverseScaleY = PageHeight / height;
        foreach (var line in ocrResult.Lines)
        {
            result.Lines.Add(new OcrLineInfo
            {
                Text = line.Text,
                Words = line.Words.Select(word => new OcrWordInfo
                {
                    Text = word.Text,
                    Bounds = new PointInfo(
                        Math.Round(word.BoundingRect.X * inverseScaleX, 2),
                        Math.Round(word.BoundingRect.Y * inverseScaleY, 2),
                        Math.Round(word.BoundingRect.Width * inverseScaleX, 2),
                        Math.Round(word.BoundingRect.Height * inverseScaleY, 2))
                }).ToList()
            });
        }

        return result;
    }

    private static byte[] RenderPagePixels(
        IReadOnlyList<EditableLayerRecord> layers,
        int width,
        int height,
        SpikeOptions options)
    {
        var pixels = new byte[width * height * 4];
        Array.Fill(pixels, (byte)255);
        var scaleX = width / PageWidth;
        var scaleY = height / PageHeight;
        var thicknessScale = width / 600.0;

        foreach (var layer in layers)
        {
            foreach (var stroke in layer.Strokes)
            {
                PointF? previous = null;
                var drawing = false;
                foreach (var point in stroke.Points)
                {
                    var mapped = new PointF(
                        (float)((RawMaxY - point.Y) * scaleX),
                        (float)(point.X * scaleY));
                    if (point.Phase == RecordedPointPhase.Begin)
                    {
                        previous = mapped;
                        drawing = true;
                        continue;
                    }

                    if (point.Phase is RecordedPointPhase.Move or RecordedPointPhase.End)
                    {
                        if (drawing && previous.HasValue)
                        {
                            var pressure = Math.Clamp((point.Pressure - 334f) / (2047f - 334f), 0f, 1f);
                            var thickness = Math.Max(2f, (1.5f + pressure * 4f) * (float)thicknessScale);
                            DrawLine(pixels, width, height, previous.Value, mapped, thickness);
                        }

                        previous = mapped;
                        if (point.Phase == RecordedPointPhase.End)
                        {
                            drawing = false;
                        }
                    }
                }
            }
        }

        return pixels;
    }

    private static void DrawLine(byte[] pixels, int width, int height, PointF a, PointF b, float thickness)
    {
        var radius = Math.Max(1, (int)Math.Round(thickness / 2f));
        var dx = b.X - a.X;
        var dy = b.Y - a.Y;
        var steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt((dx * dx) + (dy * dy))));
        for (var step = 0; step <= steps; step++)
        {
            var t = step / (float)steps;
            FillDisc(
                pixels,
                width,
                height,
                (int)Math.Round(a.X + (dx * t)),
                (int)Math.Round(a.Y + (dy * t)),
                radius);
        }
    }

    private static void FillDisc(byte[] pixels, int width, int height, int cx, int cy, int radius)
    {
        var radiusSquared = radius * radius;
        for (var y = cy - radius; y <= cy + radius; y++)
        {
            if (y < 0 || y >= height)
            {
                continue;
            }

            for (var x = cx - radius; x <= cx + radius; x++)
            {
                if (x < 0 || x >= width)
                {
                    continue;
                }

                var dx = x - cx;
                var dy = y - cy;
                if ((dx * dx) + (dy * dy) > radiusSquared)
                {
                    continue;
                }

                var offset = ((y * width) + x) * 4;
                pixels[offset] = 140;
                pixels[offset + 1] = 72;
                pixels[offset + 2] = 24;
                pixels[offset + 3] = 255;
            }
        }
    }
}
