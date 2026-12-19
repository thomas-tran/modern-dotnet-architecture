namespace ServiceMind.Requests.Domain;

internal enum IntakeVerdict { Invalid, Create, Repeat, Changed, Hidden }

internal enum TermsVerdict { Hidden, OutsideCatalogue, ReuseUnavailable, ReuseLimited, Stale, Unchanged, Revise }

internal enum CancelVerdict { Hidden, Stale, AlreadyCancelled, Cancel }

/// <summary>
/// The intake, terms and cancellation rules of a case, with no I/O. Each rule hides the case from anyone but its
/// requester first, so a refusal never tells another caller that the case exists. Approval is in
/// <see cref="ApprovalPolicy"/>.
/// </summary>
internal static class CaseLifecycle
{
    public const int MaximumIdLength = 64;
    public const int MaximumTicketLength = 1000;

    /// <summary>A case ID is 1 to 64 ASCII letters, digits or hyphens. A ticket is non-blank and at most 1000 characters.</summary>
    public static bool IsValidIntake(string? id, string? ticket) =>
        id is { Length: > 0 and <= MaximumIdLength } && id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
        && !string.IsNullOrWhiteSpace(ticket) && ticket.Length <= MaximumTicketLength;

    /// <summary>A repeated intake with the original ticket returns the saved case. Changed input under the ID conflicts.</summary>
    public static IntakeVerdict Submit(string requester, string? id, string? ticket, RequestCase? existing)
    {
        if (!IsValidIntake(id, ticket))
            return IntakeVerdict.Invalid;
        if (existing is null)
            return IntakeVerdict.Create;
        if (existing.Requester != requester)
            return IntakeVerdict.Hidden;
        return existing.Ticket == ticket ? IntakeVerdict.Repeat : IntakeVerdict.Changed;
    }

    /// <summary>
    /// Only the requester sets terms, only while review is open, and only against the revision they saw. Reusing an
    /// existing database is a term too, and only the host's reuse policy allows it.
    /// </summary>
    public static TermsVerdict ConfirmTerms(string requester, RequestCase? current, int expected, int days,
        bool reuse = false, DatabaseReusePolicy? reusePolicy = null)
    {
        if (current is null || current.Requester != requester)
            return TermsVerdict.Hidden;
        if (!CatalogueTerms.Allows(days))
            return TermsVerdict.OutsideCatalogue;
        switch (DatabaseReusePolicy.Check(reusePolicy, requester, days, reuse))
        {
            case ReuseVerdict.Unavailable:
                return TermsVerdict.ReuseUnavailable;
            case ReuseVerdict.Limited:
                return TermsVerdict.ReuseLimited;
        }

        if (current.Revision != expected || current.State is not (CaseStates.AwaitingTerms or CaseStates.PendingReview))
            return TermsVerdict.Stale;
        return current.Days == days && current.ReuseDatabase == reuse ? TermsVerdict.Unchanged : TermsVerdict.Revise;
    }

    /// <summary>
    /// The requester may cancel at any revision they saw, including after approval. A repeated cancellation returns the
    /// cancelled case. Cancelling an approved case keeps its decision and owes Fulfilment a cancel instruction.
    /// </summary>
    public static CancelVerdict Cancel(string requester, RequestCase? current, int expected)
    {
        if (current is null || current.Requester != requester)
            return CancelVerdict.Hidden;
        if (current.Revision != expected)
            return CancelVerdict.Stale;
        return current.State == CaseStates.Cancelled ? CancelVerdict.AlreadyCancelled : CancelVerdict.Cancel;
    }
}
