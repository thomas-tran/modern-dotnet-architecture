using System.Security.Cryptography;
using System.Text;

namespace ServiceMind.Requests.Domain;

/// <summary>
/// The committed result of one approval attempt, kept so a retry after a lost reply returns the same decision. The
/// scope is the tenant, the reviewer and the retry key. The fingerprint is the validated input: case and expected
/// revision. Chapter 11 describes the design.
/// </summary>
internal sealed record ApprovalReceipt(
    string Tenant,
    string ReviewerId,
    string RetryKey,
    string Fingerprint,
    string RequestId,
    string DecisionId,
    DateTimeOffset RecordedAt,
    DateTimeOffset ExpiresAt);

internal enum ReceiptVerdict { Replay, KeyReused }

internal static class ApprovalReceipts
{
    public const int MaximumKeyLength = 128;

    /// <summary>A retry key is 1 to 128 ASCII letters, digits, hyphens, underscores, dots or colons.</summary>
    public static bool IsValidKey(string key) =>
        key is { Length: > 0 and <= MaximumKeyLength }
        && key.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.' or ':');

    /// <summary>
    /// A stable digest of the accepted fields. Whitespace and property order in the HTTP body cannot change it; a
    /// different case or expected revision does.
    /// </summary>
    public static string Fingerprint(string requestId, int expectedRevision) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"approve\n{requestId}\n{expectedRevision}")));

    /// <summary>The same validated input replays the receipt. Different input under the same key is refused.</summary>
    public static ReceiptVerdict Compare(ApprovalReceipt receipt, string fingerprint) =>
        receipt.Fingerprint == fingerprint ? ReceiptVerdict.Replay : ReceiptVerdict.KeyReused;
}
