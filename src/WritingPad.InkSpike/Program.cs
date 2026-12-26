using System.Diagnostics;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Windows.Foundation;
using Windows.Globalization;
using Windows.Media.Ocr;
using Windows.UI.Input.Inking;
using Windows.UI.Input.Inking.Analysis;
using WritingPad.Core.Editing;
using WritingPad.Core.Live;
using WritingPad.Core.Pages;
using WritingPad.Core.Recorded;

namespace WritingPad_InkSpike;

internal static class Program
{
    private const double PageWidth = 21600;
    private const double PageHeight = 29700;

    [STAThread]
    private static int Main(string[] args)
    {
        try
        {
            return Run(args);
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine($"ERROR: {exception}");
            return 1;
        }
    }

    private static int Run(string[] args)
    {
        var options = SpikeOptions.Parse(args);
        if (options.ShowHelp)
        {
            SpikeOptions.PrintHelp();
            return 0;
        }

        var root = ResolveRepositoryRoot(options);
        if (root is null)
        {
            Console.Error.WriteLine($"Page '{options.Page}' not found in {options.Repository ?? "local/configured repository"}.");
            return 2;
        }

        var catalog = PageLoader.Load(root, options.Page);
        var editable = PageLoader.LoadEditable(root, catalog);
        var layers = editable.Layers
            .Where(layer => options.IncludeHidden || layer.IsVisible)
            .OrderBy(layer => layer.SortOrder)
            .ToList();
        var excludedLayers = editable.Layers.Count - layers.Count;
        var sourceStrokes = layers
            .SelectMany(layer => layer.Strokes.Select(stroke => (layer.Id, stroke)))
            .ToList();
        var pointCount = sourceStrokes.Sum(item => item.stroke.Points.Count);

        Console.WriteLine($"Root: {root}");
        Console.WriteLine($"Page: {catalog.Page.Title} ({catalog.Page.Id})");
        Console.WriteLine($"Layers: {layers.Count} analyzed, {excludedLayers} hidden excluded");
        Console.WriteLine($"Strokes: {sourceStrokes.Count}; points: {pointCount}");
        Console.WriteLine(
            $"Config: strokeKind={options.StrokeKind}, recognizer={options.Recognizer ?? "(default)"}, ignorePressure={options.IgnorePressure}, " +
            $"fitToCurve={options.FitToCurve}, penSize={options.PenSize}, unitsPerDip={options.UnitsPerDip}");
        Console.WriteLine();

        var output = new SpikeOutput
        {
            PageId = catalog.Page.Id,
            PageTitle = catalog.Page.Title,
            RepositoryRoot = root,
            LayerCount = editable.Layers.Count,
            AnalyzedLayerCount = layers.Count,
            ExcludedLayerCount = excludedLayers,
            SourceStrokeCount = sourceStrokes.Count,
            SourcePointCount = pointCount,
            Options = options.ToReport(),
            AvailableHandwritingRecognizers = GetHandwritingRecognizers(),
            AvailableOcrLanguages = GetOcrLanguages(),
            OcrMaxImageDimension = OcrEngine.MaxImageDimension
        };

        Console.WriteLine($"Handwriting recognizers: {string.Join(", ", output.AvailableHandwritingRecognizers)}");
        Console.WriteLine($"OCR languages: {string.Join(", ", output.AvailableOcrLanguages)}");
        Console.WriteLine($"OCR max image dimension: {output.OcrMaxImageDimension}");
        Console.WriteLine();

        if (options.Mode is "ink" or "both")
        {
            output.Ink = InkSpikeRunner.Run(layers, options);
            Console.WriteLine();
            PrintInkSummary(output.Ink);
        }

        if (options.Mode == "recognizer")
        {
            output.Recognizer = RecognizerSpikeRunner.Run(layers, options);
            Console.WriteLine();
            PrintRecognizerSummary(output.Recognizer);
        }

        if (options.Mode is "ocr" or "both")
        {
            output.Ocr = OcrSpikeRunner.Run(layers, options);
            Console.WriteLine();
            PrintOcrSummary(output.Ocr);
        }

        var outDirectory = options.ResolveOutputDirectory(root);
        Directory.CreateDirectory(outDirectory);
        if (options.WriteSvg)
        {
            output.SvgPath = SvgOverlay.Write(outDirectory, catalog.Page.Id, layers, output.Ink, output.Ocr);
        }

        var jsonPath = Path.Combine(outDirectory, $"{catalog.Page.Id}.json");
        output.JsonPath = jsonPath;
        File.WriteAllText(
            jsonPath,
            JsonSerializer.Serialize(
                output,
                new JsonSerializerOptions
                {
                    WriteIndented = true,
                    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
                }));

        Console.WriteLine();
        Console.WriteLine($"JSON: {jsonPath}");
        if (output.SvgPath is not null)
        {
            Console.WriteLine($"SVG overlay: {output.SvgPath}");
        }

        return 0;
    }

    private static string? ResolveRepositoryRoot(SpikeOptions options)
    {
        var roots = new List<string>();
        if (!string.IsNullOrWhiteSpace(options.Repository))
        {
            roots.Add(Path.GetFullPath(options.Repository));
        }
        else
        {
            var local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "WritingPad");
            roots.Add(local);
            try
            {
                var settingsPath = Path.Combine(local, "settings.json");
                if (File.Exists(settingsPath))
                {
                    using var document = JsonDocument.Parse(File.ReadAllText(settingsPath));
                    if (document.RootElement.TryGetProperty("RepositoryRoot", out var value) &&
                        value.ValueKind == JsonValueKind.String)
                    {
                        var configured = value.GetString();
                        if (!string.IsNullOrWhiteSpace(configured) && Directory.Exists(configured))
                        {
                            roots.Add(Path.GetFullPath(configured));
                        }
                    }
                }
            }
            catch
            {
                // Keep the local root as fallback.
            }
        }

        foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var pagesPath = Path.Combine(root, "pages.json");
            if (!File.Exists(pagesPath))
            {
                continue;
            }

            var store = PageStore.LoadAsync(pagesPath).GetAwaiter().GetResult();
            if (PageLoader.FindPage(store, options.Page) is not null)
            {
                return root;
            }
        }

        return null;
    }

    private static List<string> GetHandwritingRecognizers()
    {
        try
        {
            var container = new InkRecognizerContainer();
            return container.GetRecognizers().Select(recognizer => recognizer.Name).ToList();
        }
        catch (Exception exception)
        {
            return [$"ERROR: {exception.Message}"];
        }
    }

    private static List<string> GetOcrLanguages()
    {
        try
        {
            return OcrEngine.AvailableRecognizerLanguages
                .Select(language => $"{language.LanguageTag} ({language.DisplayName})")
                .ToList();
        }
        catch (Exception exception)
        {
            return [$"ERROR: {exception.Message}"];
        }
    }

    private static void PrintInkSummary(SpikeInkResult result)
    {
        Console.WriteLine($"Recognizer: {result.SelectedRecognizer ?? "(default)"}");
        Console.WriteLine($"Ink conversion: {result.InkStrokeCount} strokes in {result.ConversionMilliseconds:0.0} ms");
        Console.WriteLine($"Ink analysis: {result.AnalysisMilliseconds:0.0} ms");
        Console.WriteLine(
            $"Lines: {result.Lines.Count}; words: {result.Words.Count}; shapes: {result.Shapes.Count}; " +
            $"conversion errors: {result.ConversionErrors.Count}");
        foreach (var line in result.Lines)
        {
            Console.WriteLine(
                $"  LINE [{line.Bounds.X:0},{line.Bounds.Y:0} {line.Bounds.Width:0}x{line.Bounds.Height:0}]: {line.Text}");
        }

        foreach (var shape in result.Shapes)
        {
            Console.WriteLine(
                $"  SHAPE {shape.DrawingKind} [{shape.Bounds.X:0},{shape.Bounds.Y:0} {shape.Bounds.Width:0}x{shape.Bounds.Height:0}]");
        }
    }

    private static void PrintRecognizerSummary(SpikeRecognizerResult result)
    {
        if (result.Error is not null)
        {
            Console.WriteLine($"Recognizer error: {result.Error}");
            return;
        }

        Console.WriteLine($"Recognizer: {result.RecognizerName}");
        Console.WriteLine($"Recognizer conversion: {result.InkStrokeCount} strokes in {result.ConversionMilliseconds:0.0} ms");
        Console.WriteLine($"Recognizer recognition: {result.RecognitionMilliseconds:0.0} ms");
        Console.WriteLine($"Recognizer words: {result.Words.Count}");
        foreach (var word in result.Words)
        {
            Console.WriteLine(
                $"  WORD [{word.Bounds.X:0},{word.Bounds.Y:0} {word.Bounds.Width:0}x{word.Bounds.Height:0}]: " +
                $"{string.Join(" | ", word.Candidates)}");
        }
    }
    private static void PrintOcrSummary(SpikeOcrResult result)
    {
        if (result.Error is not null)
        {
            Console.WriteLine($"OCR error: {result.Error}");
            return;
        }

        Console.WriteLine(
            $"OCR language: {result.Language}; image: {result.ImageWidth}x{result.ImageHeight}; textAngle: {result.TextAngle}");
        Console.WriteLine(
            $"OCR render: {result.RenderMilliseconds:0.0} ms; recognition: {result.RecognitionMilliseconds:0.0} ms");
        Console.WriteLine($"OCR lines: {result.Lines.Count}");
        foreach (var line in result.Lines)
        {
            Console.WriteLine($"  OCR LINE: {line.Text}");
        }
    }
}

internal sealed record PageCatalogData(PageDefinition Page, List<RecordedPage> RecordedPages);

internal static class PageLoader
{
    public static PageDefinition? FindPage(PageStore store, string query)
    {
        return store.Pages.FirstOrDefault(page =>
                   page.Id.Equals(query, StringComparison.OrdinalIgnoreCase)) ??
               store.Pages.FirstOrDefault(page =>
                   page.Title.Contains(query, StringComparison.OrdinalIgnoreCase));
    }

    public static PageCatalogData Load(string root, string query)
    {
        var store = PageStore.LoadAsync(Path.Combine(root, "pages.json")).GetAwaiter().GetResult();
        var page = FindPage(store, query) ?? throw new InvalidOperationException($"Page '{query}' not found.");
        var recordedPages = new List<RecordedPage>();
        foreach (var segmentId in page.SegmentIds)
        {
            var livePath = Path.Combine(root, "live-segments", $"{segmentId}.json");
            var rawPath = Path.Combine(root, "raw-imports", $"{segmentId}.bin");
            if (File.Exists(livePath))
            {
                var live = LiveSegmentSerializer.LoadAsync(livePath).GetAwaiter().GetResult();
                var pageData = new RecordedPage { FileVersion = 0 };
                pageData.Points.AddRange(live.Points);
                pageData.StrokeCount = live.Points.Count(point => point.Phase == RecordedPointPhase.Begin);
                recordedPages.Add(pageData);
            }
            else if (File.Exists(rawPath))
            {
                recordedPages.Add(RecordedFileDecoder.Decode(File.ReadAllBytes(rawPath), 0));
            }
        }

        return new PageCatalogData(page, recordedPages);
    }

    public static EditablePageDocument LoadEditable(string root, PageCatalogData catalog)
    {
        var editablePath = Path.Combine(root, "editable-pages", $"{catalog.Page.Id}.json");
        if (File.Exists(editablePath))
        {
            var editable = EditablePageStore.LoadAsync(editablePath).GetAwaiter().GetResult();
            if (editable is not null)
            {
                return editable;
            }
        }

        return EditablePageFactory.FromPages(catalog.Page.Id, catalog.RecordedPages);
    }
}

internal sealed class SpikeOptions
{
    public string Page { get; private set; } = "Problem statement";
    public string? Repository { get; private set; }
    public string Mode { get; private set; } = "both";
    public InkAnalysisStrokeKind StrokeKind { get; private set; } = InkAnalysisStrokeKind.Auto;
    public bool IgnorePressure { get; private set; }
    public bool FitToCurve { get; private set; } = true;
    public double PenSize { get; private set; } = 4;
    public double UnitsPerDip { get; private set; } = 30;
    public bool IncludeHidden { get; private set; }
    public string? Recognizer { get; private set; }
    public string? OcrLanguage { get; private set; } = "en-US";
    public int OcrWidth { get; private set; } = 1600;
    public bool WriteSvg { get; private set; } = true;
    public string OutputDirectory { get; private set; } = "";
    public bool ShowHelp { get; private set; }

    public string ResolveOutputDirectory(string root)
    {
        return Path.IsPathRooted(OutputDirectory) && OutputDirectory.Length > 0
            ? OutputDirectory
            : Path.Combine(root, "exports", "recognition-spike");
    }

    public static SpikeOptions Parse(string[] args)
    {
        var options = new SpikeOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "--help":
                case "-h":
                    options.ShowHelp = true;
                    break;
                case "--page":
                    options.Page = Next(args, ref i, arg);
                    break;
                case "--repo":
                    options.Repository = Next(args, ref i, arg);
                    break;
                case "--mode":
                    options.Mode = Next(args, ref i, arg).ToLowerInvariant();
                    break;
                case "--stroke-kind":
                    options.StrokeKind = Enum.Parse<InkAnalysisStrokeKind>(Next(args, ref i, arg), true);
                    break;
                case "--ignore-pressure":
                    options.IgnorePressure = ParseBool(Next(args, ref i, arg), arg);
                    break;
                case "--fit-to-curve":
                    options.FitToCurve = ParseBool(Next(args, ref i, arg), arg);
                    break;
                case "--pen-size":
                    options.PenSize = double.Parse(Next(args, ref i, arg), CultureInfo.InvariantCulture);
                    break;
                case "--units-per-dip":
                    options.UnitsPerDip = double.Parse(Next(args, ref i, arg), CultureInfo.InvariantCulture);
                    break;
                case "--include-hidden":
                    options.IncludeHidden = ParseBool(Next(args, ref i, arg), arg);
                    break;
                case "--recognizer":
                    options.Recognizer = Next(args, ref i, arg);
                    break;
                case "--ocr-language":
                    options.OcrLanguage = Next(args, ref i, arg);
                    break;
                case "--ocr-width":
                    options.OcrWidth = int.Parse(Next(args, ref i, arg), CultureInfo.InvariantCulture);
                    break;
                case "--svg":
                    options.WriteSvg = ParseBool(Next(args, ref i, arg), arg);
                    break;
                case "--out":
                    options.OutputDirectory = Next(args, ref i, arg);
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {arg}. Use --help.");
            }
        }

        return options;
    }

    public static void PrintHelp()
    {
        Console.WriteLine("""
            WritingPad Ink/OCR spike

            Usage:
              dotnet run --project src/WritingPad.InkSpike -- [options]

            Options:
              --page <title-or-id>          Page title fragment or ID (default: "Problem statement")
              --repo <path>                 Repository root (default: local app data, then configured repository)
              --mode ink|ocr|both|recognizer Recognition mode (default: both)
              --stroke-kind auto|writing|drawing
                                           InkAnalyzer stroke data kind (default: auto)
              --ignore-pressure true|false  InkDrawingAttributes.IgnorePressure (default: false)
              --fit-to-curve true|false     InkDrawingAttributes.FitToCurve (default: true)
              --pen-size <number>           InkDrawingAttributes.Size in DIP (default: 4)
              --units-per-dip <number>      Note units per Ink DIP (default: 30)
              --include-hidden true|false   Include hidden layers (default: false)
              --recognizer <name-fragment>  Select handwriting recognizer for recognizer mode
              --ocr-language <tag>          OCR language tag, e.g. en-US (default: en-US)
              --ocr-width <pixels>          Rendered OCR image width (default: 1600)
              --svg true|false              Write SVG overlay (default: true)
              --out <path>                  Output directory (default: <root>/exports/recognition-spike)
              --help                        Show this help
            """);
    }

    public object ToReport() => new
    {
        Page,
        Mode,
        StrokeKind = StrokeKind.ToString(),
        IgnorePressure,
        FitToCurve,
        PenSize,
        UnitsPerDip,
        IncludeHidden,
        OcrLanguage,
        OcrWidth
    };

    private static string Next(string[] args, ref int index, string name)
    {
        if (index + 1 >= args.Length)
        {
            throw new ArgumentException($"Missing value for {name}");
        }

        index++;
        return args[index];
    }

    private static bool ParseBool(string value, string name)
    {
        return bool.TryParse(value, out var result)
            ? result
            : throw new ArgumentException($"Expected true or false for {name}, got '{value}'");
    }
}

internal sealed class SpikeOutput
{
    public string PageId { get; set; } = "";
    public string PageTitle { get; set; } = "";
    public string RepositoryRoot { get; set; } = "";
    public int LayerCount { get; set; }
    public int AnalyzedLayerCount { get; set; }
    public int ExcludedLayerCount { get; set; }
    public int SourceStrokeCount { get; set; }
    public int SourcePointCount { get; set; }
    public object? Options { get; set; }
    public List<string> AvailableHandwritingRecognizers { get; set; } = [];
    public List<string> AvailableOcrLanguages { get; set; } = [];
    public uint OcrMaxImageDimension { get; set; }
    public SpikeInkResult? Ink { get; set; }
    public SpikeOcrResult? Ocr { get; set; }
    public SpikeRecognizerResult? Recognizer { get; set; }
    public string JsonPath { get; set; } = "";
    public string? SvgPath { get; set; }
}

internal sealed class SpikeInkResult
{
    public string? SelectedRecognizer { get; set; }
    public int InkStrokeCount { get; set; }
    public double ConversionMilliseconds { get; set; }
    public double AnalysisMilliseconds { get; set; }
    public List<string> ConversionErrors { get; set; } = [];
    public List<InkLineInfo> Lines { get; set; } = [];
    public List<InkWordInfo> Words { get; set; } = [];
    public List<InkShapeInfo> Shapes { get; set; } = [];
}

internal sealed class InkLineInfo
{
    public uint Id { get; set; }
    public string Text { get; set; } = "";
    public int IndentLevel { get; set; }
    public PointInfo Bounds { get; set; } = new();
    public PointInfo RotatedBounds { get; set; } = new();
    public List<string> StrokeIds { get; set; } = [];
}

internal sealed class InkWordInfo
{
    public uint Id { get; set; }
    public string Text { get; set; } = "";
    public List<string> Alternates { get; set; } = [];
    public PointInfo Bounds { get; set; } = new();
    public PointInfo RotatedBounds { get; set; } = new();
    public List<string> StrokeIds { get; set; } = [];
}

internal sealed class InkShapeInfo
{
    public uint Id { get; set; }
    public string DrawingKind { get; set; } = "";
    public PointInfo Bounds { get; set; } = new();
    public PointInfo RotatedBounds { get; set; } = new();
    public PointInfo Center { get; set; } = new();
    public List<PointInfo> Points { get; set; } = [];
    public List<string> StrokeIds { get; set; } = [];
}

internal sealed class SpikeRecognizerResult
{
    public string? Error { get; set; }
    public string RecognizerName { get; set; } = "";
    public int InkStrokeCount { get; set; }
    public double ConversionMilliseconds { get; set; }
    public double RecognitionMilliseconds { get; set; }
    public List<string> ConversionErrors { get; set; } = [];
    public List<RecognizerWordInfo> Words { get; set; } = [];
}

internal sealed class RecognizerWordInfo
{
    public List<string> Candidates { get; set; } = [];
    public PointInfo Bounds { get; set; } = new();
    public List<string> StrokeIds { get; set; } = [];
}

internal sealed class SpikeOcrResult
{
    public string? Error { get; set; }
    public string Language { get; set; } = "";
    public int ImageWidth { get; set; }
    public int ImageHeight { get; set; }
    public double RenderMilliseconds { get; set; }
    public double RecognitionMilliseconds { get; set; }
    public double? TextAngle { get; set; }
    public string Text { get; set; } = "";
    public List<OcrLineInfo> Lines { get; set; } = [];
}

internal sealed class OcrLineInfo
{
    public string Text { get; set; } = "";
    public List<OcrWordInfo> Words { get; set; } = [];
}

internal sealed class OcrWordInfo
{
    public string Text { get; set; } = "";
    public PointInfo Bounds { get; set; } = new();
}

internal sealed class PointInfo
{
    public PointInfo()
    {
    }

    public PointInfo(double x, double y)
    {
        X = x;
        Y = y;
    }

    public PointInfo(double x, double y, double width, double height)
    {
        X = x;
        Y = y;
        Width = width;
        Height = height;
    }

    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}

internal readonly record struct PointF(float X, float Y);




