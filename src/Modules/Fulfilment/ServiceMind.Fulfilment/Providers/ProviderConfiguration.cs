namespace ServiceMind.Fulfilment.Providers;

internal static class ProviderConfiguration
{
    public static string Required(string? value, string name) =>
        string.IsNullOrWhiteSpace(value) ? throw new InvalidOperationException($"Configure {name}.") : value;
}
