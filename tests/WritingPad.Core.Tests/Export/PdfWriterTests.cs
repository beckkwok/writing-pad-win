using WritingPad.Core.Export;

namespace WritingPad.Core.Tests.Export;

public sealed class PdfWriterTests
{
    [Fact]
    public void Write_ProducesPdfWithEmbeddedImage()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-{Guid.NewGuid():N}.pdf");
        try
        {
            var rgb = new byte[2 * 2 * 3];
            PdfWriter.Write(path, 2, 2, rgb);

            var bytes = File.ReadAllBytes(path);
            var text = System.Text.Encoding.ASCII.GetString(bytes);

            Assert.StartsWith("%PDF-1.4", text);
            Assert.Contains("/Subtype /Image", text);
            Assert.Contains("/Width 2 /Height 2", text);
            Assert.EndsWith("%%EOF\n", text);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    [Fact]
    public void Write_RejectsMismatchedRgbLength()
    {
        var path = Path.Combine(Path.GetTempPath(), $"writingpad-{Guid.NewGuid():N}.pdf");
        try
        {
            Assert.Throws<ArgumentException>(() => PdfWriter.Write(path, 2, 2, new byte[4]));
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
