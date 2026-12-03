using System.Text;
using WritingPad.Core.Protocol;

namespace WritingPad.Core.Tests.Protocol;

public sealed class Crc32Tests
{
    [Fact]
    public void Compute_MatchesKnownVector()
    {
        var crc = Crc32.Compute(Encoding.ASCII.GetBytes("123456789"));

        Assert.Equal(0xCBF43926u, crc);
    }

    [Fact]
    public void Compute_IsEmptySafe()
    {
        Assert.Equal(0u, Crc32.Compute([]));
    }

    [Fact]
    public void Append_MatchesCompute()
    {
        var data = Encoding.ASCII.GetBytes("hello wacom");
        var crc = Crc32.Compute(data);

        Assert.Equal(crc, Crc32.Append(0xFFFFFFFFu, data) ^ 0xFFFFFFFFu);
    }
}
