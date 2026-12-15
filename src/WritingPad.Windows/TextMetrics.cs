using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Text;
using Windows.UI.Text;
using WritingPad.Core.Editing;

namespace WritingPad_Windows;

internal static class TextMetrics
{
    private static readonly CanvasDevice Device = CanvasDevice.GetSharedDevice();

    public static double MeasureWidth(EditableTextRecord text)
    {
        return MeasureWidth(
            text.Text,
            text.FontFamily,
            text.FontSize,
            text.IsBold,
            text.IsItalic);
    }

    public static double MeasureWidth(
        string text,
        string fontFamily,
        double fontSize,
        bool isBold,
        bool isItalic)
    {
        if (string.IsNullOrEmpty(text))
        {
            return 0;
        }

        using var format = new CanvasTextFormat
        {
            FontFamily = fontFamily,
            FontSize = (float)fontSize,
            FontWeight = isBold
                ? Microsoft.UI.Text.FontWeights.Bold
                : Microsoft.UI.Text.FontWeights.Normal,
            FontStyle = isItalic ? FontStyle.Italic : FontStyle.Normal,
            WordWrapping = CanvasWordWrapping.NoWrap
        };
        using var layout = new CanvasTextLayout(Device, text, format, 100000f, 100000f);
        return Math.Max(1, layout.LayoutBounds.Width);
    }
}
