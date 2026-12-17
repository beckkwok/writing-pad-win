using System.Diagnostics;
using System.Numerics;
using Windows.Foundation;
using Windows.UI.Input.Inking;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad_InkSpike;

internal static class RecognizerSpikeRunner
{
    private const double RawMaxY = 21600;

    public static SpikeRecognizerResult Run(IReadOnlyList<EditableLayerRecord> layers, SpikeOptions options)
    {
        var result = new SpikeRecognizerResult();
        var builder = new InkStrokeBuilder();
        builder.SetDefaultDrawingAttributes(new InkDrawingAttributes
        {
            FitToCurve = options.FitToCurve,
            IgnorePressure = options.IgnorePressure,
            Size = new Size(options.PenSize, options.PenSize)
        });

        var strokeIds = new Dictionary<uint, string>();
        var strokeContainer = new InkStrokeContainer();
        var conversionWatch = Stopwatch.StartNew();
        foreach (var layer in layers)
        {
            foreach (var stroke in layer.Strokes)
            {
                var points = new List<InkPoint>();
                foreach (var point in stroke.Points)
                {
                    if (point.Phase == RecordedPointPhase.Hover)
                    {
                        continue;
                    }

                    var position = new Point(
                        (RawMaxY - point.Y) / options.UnitsPerDip,
                        point.X / options.UnitsPerDip);
                    var pressure = Math.Clamp((point.Pressure - 334f) / (2047f - 334f), 0f, 1f);
                    points.Add(new InkPoint(position, pressure));
                }

                if (points.Count == 0)
                {
                    continue;
                }

                try
                {
                    var inkStroke = builder.CreateStrokeFromInkPoints(points, Matrix3x2.Identity);
                    strokeContainer.AddStroke(inkStroke);
                    strokeIds[inkStroke.Id] = $"{layer.Id}/{stroke.Id}";
                }
                catch (Exception exception)
                {
                    result.ConversionErrors.Add($"{stroke.Id}: {exception.Message}");
                }
            }
        }

        conversionWatch.Stop();
        result.ConversionMilliseconds = conversionWatch.Elapsed.TotalMilliseconds;
        result.InkStrokeCount = strokeIds.Count;

        var recognizerContainer = new InkRecognizerContainer();
        var recognizers = recognizerContainer.GetRecognizers();
        var recognizer = string.IsNullOrWhiteSpace(options.Recognizer)
            ? recognizers.FirstOrDefault(item =>
                item.Name.Contains("English (US)", StringComparison.OrdinalIgnoreCase)) ??
              recognizers.FirstOrDefault()
            : recognizers.FirstOrDefault(item =>
                item.Name.Contains(options.Recognizer, StringComparison.OrdinalIgnoreCase));
        if (recognizer is null)
        {
            result.Error = string.IsNullOrWhiteSpace(options.Recognizer)
                ? "No handwriting recognizer available."
                : $"No handwriting recognizer matched '{options.Recognizer}'. " +
                  $"Available: {string.Join(", ", recognizers.Select(item => item.Name))}";
            return result;
        }

        result.RecognizerName = recognizer.Name;
        recognizerContainer.SetDefaultRecognizer(recognizer);

        var recognitionWatch = Stopwatch.StartNew();
        var recognitionResults = recognizerContainer
            .RecognizeAsync(strokeContainer, InkRecognitionTarget.All)
            .AsTask()
            .GetAwaiter()
            .GetResult();
        recognitionWatch.Stop();
        result.RecognitionMilliseconds = recognitionWatch.Elapsed.TotalMilliseconds;

        foreach (var recognition in recognitionResults)
        {
            var candidates = recognition.GetTextCandidates();
            result.Words.Add(new RecognizerWordInfo
            {
                Candidates = candidates.ToList(),
                Bounds = new PointInfo(
                    Math.Round(recognition.BoundingRect.X * options.UnitsPerDip, 2),
                    Math.Round(recognition.BoundingRect.Y * options.UnitsPerDip, 2),
                    Math.Round(recognition.BoundingRect.Width * options.UnitsPerDip, 2),
                    Math.Round(recognition.BoundingRect.Height * options.UnitsPerDip, 2)),
                StrokeIds = recognition.GetStrokes()
                    .Select(stroke => strokeIds.TryGetValue(stroke.Id, out var source) ? source : $"ink:{stroke.Id}")
                    .ToList()
            });
        }

        return result;
    }
}
