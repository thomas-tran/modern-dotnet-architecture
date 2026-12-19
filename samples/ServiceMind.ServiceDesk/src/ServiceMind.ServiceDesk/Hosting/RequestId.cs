namespace ServiceMind.ServiceDesk;

internal static class RequestId
{
    internal static bool IsValid(string? id) => id is { Length: > 0 and <= 64 }
        && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-');
}
