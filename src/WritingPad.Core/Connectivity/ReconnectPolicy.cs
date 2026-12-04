namespace WritingPad.Core.Connectivity;

public sealed class ReconnectPolicy
{
    public ReconnectPolicy(
        int maxAttempts = 8,
        TimeSpan? initialDelay = null,
        TimeSpan? maxDelay = null)
    {
        if (maxAttempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(maxAttempts));
        }

        InitialDelay = initialDelay ?? TimeSpan.FromSeconds(1);
        MaxDelay = maxDelay ?? TimeSpan.FromSeconds(15);
        if (InitialDelay <= TimeSpan.Zero || MaxDelay < InitialDelay)
        {
            throw new ArgumentOutOfRangeException(nameof(initialDelay));
        }

        MaxAttempts = maxAttempts;
    }

    public int MaxAttempts { get; }

    public TimeSpan InitialDelay { get; }

    public TimeSpan MaxDelay { get; }

    public TimeSpan GetDelay(int attemptNumber)
    {
        if (attemptNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attemptNumber));
        }

        var multiplier = Math.Pow(2, attemptNumber - 1);
        var ticks = Math.Min(InitialDelay.Ticks * multiplier, MaxDelay.Ticks);
        return TimeSpan.FromTicks((long)ticks);
    }
}
