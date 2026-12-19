namespace ServiceMind.Requests.Domain;

internal enum EvidenceVerdict { Hidden, NotOpen, Allowed }

/// <summary>
/// The evidence rules of a case, with no I/O. A contractor proves their training with a presentation bound to a
/// challenge for the current revision; a training verifier records an internal course completion for staff. Either
/// way Requests keeps the receipt with the case revision it was accepted for.
/// </summary>
internal static class EvidenceRules
{
    /// <summary>Only the contractor who requested the case may ask for a challenge, once the terms are confirmed.</summary>
    public static EvidenceVerdict Challenge(string requester, RequestCase? current)
    {
        if (current is null || current.Requester != requester || !current.Contractor)
            return EvidenceVerdict.Hidden;
        return current.State is CaseStates.Approved or CaseStates.PendingReview
            ? EvidenceVerdict.Allowed
            : EvidenceVerdict.NotOpen;
    }

    /// <summary>An internal completion applies to an approved staff case only.</summary>
    public static EvidenceVerdict InternalTraining(RequestCase? current)
    {
        if (current is null)
            return EvidenceVerdict.Hidden;
        return current is { Contractor: false, State: CaseStates.Approved }
            ? EvidenceVerdict.Allowed
            : EvidenceVerdict.NotOpen;
    }
}
