using WritingPad.Core.Connectivity;

namespace WritingPad.Core.Tests.Connectivity;

public sealed class ReconnectPolicyTests
{
    [Fact]
    public void GetDelay_UsesCappedExponentialBackoff()
    {
        var policy = new ReconnectPolicy(
            maxAttempts: 8,
            initialDelay: TimeSpan.FromSeconds(1),
            maxDelay: TimeSpan.FromSeconds(15));

        Assert.Equal(TimeSpan.FromSeconds(1), policy.GetDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(2), policy.GetDelay(2));
        Assert.Equal(TimeSpan.FromSeconds(4), policy.GetDelay(3));
        Assert.Equal(TimeSpan.FromSeconds(8), policy.GetDelay(4));
        Assert.Equal(TimeSpan.FromSeconds(15), policy.GetDelay(5));
        Assert.Equal(TimeSpan.FromSeconds(15), policy.GetDelay(20));
    }

    [Fact]
    public void Constructor_RejectsInvalidAttemptCount()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReconnectPolicy(maxAttempts: 0));
    }

    [Fact]
    public void Constructor_RejectsInvalidDelayRange()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new ReconnectPolicy(
                initialDelay: TimeSpan.FromSeconds(10),
                maxDelay: TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void GetDelay_RejectsNonPositiveAttempt()
    {
        var policy = new ReconnectPolicy();

        Assert.Throws<ArgumentOutOfRangeException>(() => policy.GetDelay(0));
    }
}
