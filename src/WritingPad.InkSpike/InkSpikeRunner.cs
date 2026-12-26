using System.Diagnostics;
using System.Numerics;
using Windows.Foundation;
using Windows.UI.Input.Inking;
using Windows.UI.Input.Inking.Analysis;
using WritingPad.Core.Editing;
using WritingPad.Core.Recorded;

namespace WritingPad_InkSpike;

internal static class InkSpikeRunner
{
    private const double RawMaxY = 21600;

    public static SpikeInkResult Run(IReadOnlyList<EditableLayerRecord> layers, SpikeOptions options)
    {
        var result = new SpikeInkResult();
        var builder = new InkStrokeBuilder();
        builder.SetDefaultDrawingAttributes(new InkDrawingAttributes
        {
            FitToCurve = options.FitToCurve,
            IgnorePressure = options.IgnorePressure,
            Size = new Size(options.PenSize, options.PenSize)
        });

        var strokeIds = new Dictionary<uint, string>();
        var inkStrokes = new List<InkStroke>();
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
                    inkStrokes.Add(inkStroke);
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
        result.InkStrokeCount = inkStrokes.Count;

        if (!string.IsNullOrWhiteSpace(options.Recognizer))
        {
            var container = new InkRecognizerContainer();
            var recognizer = container.GetRecognizers().FirstOrDefault(item =>
                item.Name.Contains(options.Recognizer, StringComparison.OrdinalIgnoreCase));
            if (recognizer is null)
            {
                throw new InvalidOperationException("No handwriting recognizer matched: " + options.Recognizer);
            }

            container.SetDefaultRecognizer(recognizer);
            result.SelectedRecognizer = recognizer.Name;
        }

        var analyzer = new InkAnalyzer();
        foreach (var stroke in inkStrokes)
        {
            analyzer.AddDataForStroke(stroke);
            if (options.StrokeKind != InkAnalysisStrokeKind.Auto)
            {
                analyzer.SetStrokeDataKind(stroke.Id, options.StrokeKind);
            }
        }

        var analysisWatch = Stopwatch.StartNew();
        analyzer.AnalyzeAsync().AsTask().GetAwaiter().GetResult();
        analysisWatch.Stop();
        result.AnalysisMilliseconds = analysisWatch.Elapsed.TotalMilliseconds;

        WalkNode(analyzer.AnalysisRoot, result, options, strokeIds);
        return result;
    }

    private static void WalkNode(
        IInkAnalysisNode node,
        SpikeInkResult result,
        SpikeOptions options,
        IReadOnlyDictionary<uint, string> strokeIds)
    {
        switch (node.Kind)
        {
            case InkAnalysisNodeKind.Line when node is InkAnalysisLine line:
                result.Lines.Add(new InkLineInfo
                {
                    Id = line.Id,
                    Text = line.RecognizedText,
                    IndentLevel = line.IndentLevel,
                    Bounds = ToNoteRect(line.BoundingRect, options),
                    RotatedBounds = ToNoteRect(line.RotatedBoundingRect, options),
                    StrokeIds = line.GetStrokeIds().Select(id => MapStrokeId(id, strokeIds)).ToList()
                });
                break;
            case InkAnalysisNodeKind.InkWord when node is InkAnalysisInkWord word:
                result.Words.Add(new InkWordInfo
                {
                    Id = word.Id,
                    Text = word.RecognizedText,
                    Alternates = word.TextAlternates?.ToList() ?? [],
                    Bounds = ToNoteRect(word.BoundingRect, options),
                    RotatedBounds = ToNoteRect(word.RotatedBoundingRect, options),
                    StrokeIds = word.GetStrokeIds().Select(id => MapStrokeId(id, strokeIds)).ToList()
                });
                break;
            case InkAnalysisNodeKind.InkDrawing when node is InkAnalysisInkDrawing drawing:
                result.Shapes.Add(new InkShapeInfo
                {
                    Id = drawing.Id,
                    DrawingKind = drawing.DrawingKind.ToString(),
                    Bounds = ToNoteRect(drawing.BoundingRect, options),
                    RotatedBounds = ToNoteRect(drawing.RotatedBoundingRect, options),
                    Center = new PointInfo(
                        drawing.Center.X * options.UnitsPerDip,
                        drawing.Center.Y * options.UnitsPerDip),
                    Points = drawing.Points
                        .Select(point => new PointInfo(
                            point.X * options.UnitsPerDip,
                            point.Y * options.UnitsPerDip))
                        .ToList(),
                    StrokeIds = drawing.GetStrokeIds().Select(id => MapStrokeId(id, strokeIds)).ToList()
                });
                break;
        }

        if (node.Children is null)
        {
            return;
        }

        foreach (var child in node.Children)
        {
            WalkNode(child, result, options, strokeIds);
        }
    }

    private static string MapStrokeId(uint id, IReadOnlyDictionary<uint, string> strokeIds)
    {
        return strokeIds.TryGetValue(id, out var source) ? source : $"ink:{id}";
    }

    private static PointInfo ToNoteRect(Rect rect, SpikeOptions options)
    {
        return new PointInfo(
            Math.Round(rect.X * options.UnitsPerDip, 2),
            Math.Round(rect.Y * options.UnitsPerDip, 2),
            Math.Round(rect.Width * options.UnitsPerDip, 2),
            Math.Round(rect.Height * options.UnitsPerDip, 2));
    }

    private static PointInfo ToNoteRect(IReadOnlyList<Point> points, SpikeOptions options)
    {
        if (points.Count == 0)
        {
            return new PointInfo();
        }

        var minX = points.Min(point => point.X);
        var minY = points.Min(point => point.Y);
        var maxX = points.Max(point => point.X);
        var maxY = points.Max(point => point.Y);
        return new PointInfo(
            Math.Round(minX * options.UnitsPerDip, 2),
            Math.Round(minY * options.UnitsPerDip, 2),
            Math.Round((maxX - minX) * options.UnitsPerDip, 2),
            Math.Round((maxY - minY) * options.UnitsPerDip, 2));
    }
}


