namespace ServiceMind.Lessons;

internal static class BacklogLesson
{
    public static (long Pending, long Seconds) Calculate(int arrival, int service,
        int outageSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(arrival);
        ArgumentOutOfRangeException.ThrowIfNegative(service);
        ArgumentOutOfRangeException.ThrowIfNegative(outageSeconds);
        var pending = checked((long)arrival * outageSeconds);
        if (pending == 0) return (0, 0);
        if (service <= arrival)
            throw new InvalidOperationException(
                "Backlog cannot drain without spare completion capacity.");
        var spare = (long)service - arrival;
        // Round up to whole seconds, as in the constant-rate discrete model.
        return (pending, checked((pending + spare - 1) / spare));
    }

    public static void Run(int arrival = 40, int service = 60, int outageSeconds = 60)
    {
        var result = Calculate(arrival, service, outageSeconds);
        if ((arrival, service, outageSeconds) == (40, 60, 60))
            Check.That(result == (2400, 120), "Unexpected baseline arithmetic.");
        Console.WriteLine($"Illustrative backlog: {result.Pending} operations; " +
            $"idealised drain: {result.Seconds} seconds.");
    }
}
