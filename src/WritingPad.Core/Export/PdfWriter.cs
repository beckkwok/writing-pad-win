using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace WritingPad.Core.Export;

public static class PdfWriter
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;
    private const double Margin = 24;

    public static void Write(string path, int width, int height, ReadOnlySpan<byte> rgb)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive.");
        }

        if (rgb.Length != width * height * 3)
        {
            throw new ArgumentException("RGB data length does not match the image dimensions.", nameof(rgb));
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var compressed = Compress(rgb);
        var content = Encoding.ASCII.GetBytes(
            "q\n" +
            $"{Invariant(PageWidth - (2 * Margin))} 0 0 {Invariant(PageHeight - (2 * Margin))} " +
            $"{Invariant(Margin)} {Invariant(Margin)} cm\n" +
            "/Im0 Do\n" +
            "Q\n");

        using var output = File.Create(path);
        WriteAscii(output, "%PDF-1.4\n%");
        output.Write([0xFF, 0xFF, 0xFF, 0xFF]);
        WriteAscii(output, "\n");

        var offsets = new long[6];
        offsets[1] = output.Position;
        WriteAscii(output, "1 0 obj\n<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");

        offsets[2] = output.Position;
        WriteAscii(output, "2 0 obj\n<< /Type /Pages /Kids [3 0 R] /Count 1 >>\nendobj\n");

        offsets[3] = output.Position;
        WriteAscii(
            output,
            "3 0 obj\n" +
            "<< /Type /Page /Parent 2 0 R " +
            $"/MediaBox [0 0 {Invariant(PageWidth)} {Invariant(PageHeight)}] " +
            "/Resources << /XObject << /Im0 5 0 R >> >> " +
            "/Contents 4 0 R >>\n" +
            "endobj\n");

        offsets[4] = output.Position;
        WriteAscii(
            output,
            $"4 0 obj\n<< /Length {content.Length} >>\nstream\n");
        output.Write(content);
        WriteAscii(output, "endstream\nendobj\n");

        offsets[5] = output.Position;
        WriteAscii(
            output,
            "5 0 obj\n" +
            "<< /Type /XObject /Subtype /Image " +
            $"/Width {width} /Height {height} " +
            "/ColorSpace /DeviceRGB /BitsPerComponent 8 " +
            $"/Filter /FlateDecode /Length {compressed.Length} >>\n" +
            "stream\n");
        output.Write(compressed);
        WriteAscii(output, "\nendstream\nendobj\n");

        var xref = output.Position;
        WriteAscii(output, "xref\n0 6\n");
        WriteAscii(output, "0000000000 65535 f \n");
        for (var i = 1; i <= 5; i++)
        {
            WriteAscii(output, $"{offsets[i].ToString("0000000000", CultureInfo.InvariantCulture)} 00000 n \n");
        }

        WriteAscii(
            output,
            "trailer\n<< /Size 6 /Root 1 0 R >>\n" +
            $"startxref\n{xref.ToString(CultureInfo.InvariantCulture)}\n%%EOF\n");
    }

    private static byte[] Compress(ReadOnlySpan<byte> data)
    {
        using var buffer = new MemoryStream();
        using (var stream = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
        {
            stream.Write(data);
        }

        return buffer.ToArray();
    }

    private static string Invariant(double value)
    {
        return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static void WriteAscii(Stream stream, string value)
    {
        stream.Write(Encoding.ASCII.GetBytes(value));
    }
}
