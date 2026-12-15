using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Windows.UI;
using Windows.UI.Text;
using WritingPad.Core.Editing;
using WritingPad.Core.Export;
using WritingPad.Core.Recorded;

namespace WritingPad_Windows;

internal static class PageRenderer
{
    public const int RawMaxX = 29700;
    public const int RawMaxY = 21600;
    public const double NoteWidth = RawMaxY;
    public const double NoteHeight = RawMaxX;

    private static readonly Color InkColor = Color.FromArgb(255, 24, 72, 140);
    private static readonly Color BorderColor = Color.FromArgb(255, 210, 210, 210);

    public static void DrawSegments(
        CanvasDrawingSession session,
        float width,
        float height,
        IReadOnlyList<LoadedSegment> segments,
        IReadOnlyList<EditableTextRecord>? texts = null,
        float zoom = 1f)
    {
        session.Clear(Color.FromArgb(255, 255, 255, 255));
        zoom = Math.Clamp(zoom, 0.05f, 10f);

        var allPoints = segments.SelectMany(segment => segment.Page.Points).ToList();
        if (allPoints.Count == 0 && (texts is null || texts.Count == 0))
        {
            return;
        }

        var margin = 24f;
        var minX = float.MaxValue;
        var minY = float.MaxValue;
        var maxX = float.MinValue;
        var maxY = float.MinValue;
        foreach (var point in allPoints)
        {
            var noteX = RawMaxY - point.Y;
            var noteY = point.X;
            minX = Math.Min(minX, noteX);
            minY = Math.Min(minY, noteY);
            maxX = Math.Max(maxX, noteX);
            maxY = Math.Max(maxY, noteY);
        }

        foreach (var text in texts ?? [])
        {
            var textWidth = Math.Max(1, text.Text.Length * text.FontSize * 0.6);
            var textHeight = text.FontSize * 1.2;
            minX = (float)Math.Min(minX, text.X);
            minY = (float)Math.Min(minY, text.Y);
            maxX = (float)Math.Max(maxX, text.X + textWidth);
            maxY = (float)Math.Max(maxY, text.Y + textHeight);
        }

        var contentWidth = Math.Max(1f, maxX - minX);
        var contentHeight = Math.Max(1f, maxY - minY);
        var scale = (float)Math.Min(
            (width - (2 * margin)) / contentWidth,
            (height - (2 * margin)) / contentHeight);
        if (scale <= 0)
        {
            return;
        }

        scale *= zoom;
        var offsetX = ((width - (contentWidth * scale)) / 2f) - (minX * scale);
        var offsetY = ((height - (contentHeight * scale)) / 2f) - (minY * scale);

        session.DrawRectangle(
            offsetX + (minX * scale),
            offsetY + (minY * scale),
            contentWidth * scale,
            contentHeight * scale,
            BorderColor,
            1f);

        foreach (var segment in segments)
        {
            DrawSegmentStrokes(session, segment.Page, offsetX, offsetY, scale);
        }

        DrawTexts(session, texts, offsetX, offsetY, scale);
    }

    public static async Task RenderPageToPngAsync(
        IReadOnlyList<LoadedSegment> segments,
        int width,
        int height,
        string path,
        IReadOnlyList<EditableTextRecord>? texts = null)
    {
        await RenderPageToImageAsync(segments, width, height, path, CanvasBitmapFileFormat.Png, texts);
    }

    public static async Task RenderPageToImageAsync(
        IReadOnlyList<LoadedSegment> segments,
        int width,
        int height,
        string path,
        CanvasBitmapFileFormat format,
        IReadOnlyList<EditableTextRecord>? texts = null)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        using var device = CanvasDevice.GetSharedDevice();
        using var renderTarget = new CanvasRenderTarget(device, width, height, 96);
        using (var drawingSession = renderTarget.CreateDrawingSession())
        {
            DrawSegments(drawingSession, width, height, segments, texts);
        }

        await renderTarget.SaveAsync(path, format);
    }

    public static async Task RenderPageToPdfAsync(
        IReadOnlyList<LoadedSegment> segments,
        int width,
        int height,
        string path,
        IReadOnlyList<EditableTextRecord>? texts = null)
    {
        using var device = CanvasDevice.GetSharedDevice();
        using var renderTarget = new CanvasRenderTarget(device, width, height, 96);
        using (var drawingSession = renderTarget.CreateDrawingSession())
        {
            DrawSegments(drawingSession, width, height, segments, texts);
        }

        var colors = renderTarget.GetPixelColors();
        var rgb = new byte[colors.Length * 3];
        for (var i = 0; i < colors.Length; i++)
        {
            rgb[(i * 3) + 0] = colors[i].R;
            rgb[(i * 3) + 1] = colors[i].G;
            rgb[(i * 3) + 2] = colors[i].B;
        }

        await Task.Run(() => PdfWriter.Write(path, width, height, rgb));
    }

    private static void DrawTexts(
        CanvasDrawingSession session,
        IReadOnlyList<EditableTextRecord>? texts,
        float offsetX,
        float offsetY,
        float scale)
    {
        if (texts is null)
        {
            return;
        }

        foreach (var text in texts)
        {
            using var format = new CanvasTextFormat
            {
                FontFamily = text.FontFamily,
                FontSize = (float)(text.FontSize * scale),
                FontWeight = text.IsBold ? Microsoft.UI.Text.FontWeights.Bold : Microsoft.UI.Text.FontWeights.Normal,
                FontStyle = text.IsItalic ? FontStyle.Italic : FontStyle.Normal,
                WordWrapping = CanvasWordWrapping.NoWrap
            };
            session.DrawText(
                text.Text,
                offsetX + ((float)text.X * scale),
                offsetY + ((float)text.Y * scale),
                ParseColor(text.Color),
                format);
        }
    }

    private static Color ParseColor(string value)
    {
        var hex = value.TrimStart('#');
        if (hex.Length == 6 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var rgb))
        {
            return Color.FromArgb(255, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }

        if (hex.Length == 8 && uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var argb))
        {
            return Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
        }

        return InkColor;
    }

    private static void DrawSegmentStrokes(
        CanvasDrawingSession session,
        RecordedPage page,
        float offsetX,
        float offsetY,
        float scale)
    {
        Vector2? previous = null;
        var drawing = false;

        foreach (var point in page.Points)
        {
            var mapped = Map(point, offsetX, offsetY, scale);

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
                    var thickness = 1.5f + (pressure * 4f);
                    session.DrawLine(previous.Value, mapped, InkColor, thickness);
                }

                previous = mapped;
                if (point.Phase == RecordedPointPhase.End)
                {
                    drawing = false;
                }
            }
        }
    }

    private static Vector2 Map(RecordedPoint point, float offsetX, float offsetY, float scale)
    {
        var noteX = RawMaxY - point.Y;
        var noteY = point.X;
        return new Vector2(
            offsetX + ((float)noteX * scale),
            offsetY + ((float)noteY * scale));
    }
}
