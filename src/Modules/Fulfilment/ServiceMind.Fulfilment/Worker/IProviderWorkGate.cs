namespace ServiceMind.Fulfilment;

/// <summary>
/// Lets an operator hold provider work, for a maintenance window or a recovery drill. While held, the worker leases no
/// task; expiries are still recorded. Without a registration provider work is never held.
/// </summary>
public interface IProviderWorkGate
{
    ValueTask<bool> IsHeldAsync(CancellationToken ct);
}

internal sealed class OpenProviderWorkGate : IProviderWorkGate
{
    public ValueTask<bool> IsHeldAsync(CancellationToken ct) => ValueTask.FromResult(false);
}
