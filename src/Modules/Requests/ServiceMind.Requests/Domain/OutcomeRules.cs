using ServiceMind.Requests.Contracts;

namespace ServiceMind.Requests.Domain;

/// <summary>What Requests does with a provider outcome Fulfilment reports.</summary>
internal enum OutcomeVerdict
{
    /// <summary>Accept it: the case is approved at that revision and its evidence, if needed, is current.</summary>
    Accept,

    /// <summary>Cancellation already won. Keep the cancellation and release what the operation created.</summary>
    Cancelled,

    /// <summary>The case is no longer approved at the outcome's revision. Release what the operation created.</summary>
    Superseded,

    /// <summary>Training evidence the task needs is no longer current. Block the case and release the resource.</summary>
    EvidenceExpired
}

/// <summary>
/// The guarded acceptance of readiness, with no I/O. A <c>ResourceProvisionedV1</c> is evidence of an external result,
/// not a command to set the case ready: Requests accepts it only when the case is still approved at the revision the
/// operation started for, has not been cancelled and, for a task that needs it, still has current training evidence.
/// </summary>
internal static class OutcomeRules
{
    /// <summary>The reason code recorded with an outcome Requests did not accept.</summary>
    public static string? Reason(OutcomeVerdict verdict) => verdict switch
    {
        OutcomeVerdict.Cancelled => "cancelled",
        OutcomeVerdict.Superseded => "superseded",
        OutcomeVerdict.EvidenceExpired => "evidence-expired",
        _ => null
    };

    /// <summary>Whether accepting <paramref name="task"/> for <paramref name="current"/> needs current training evidence.</summary>
    public static bool NeedsEvidence(RequestCase current, string task) =>
        OnboardingTasks.NeedsTraining(task, current.Contractor);

    /// <summary>
    /// Classifies an outcome for <paramref name="revision"/> against the case as it is now. A blocked case accepts no
    /// further outcome: its evidence expired, and renewal belongs to a linked replacement case.
    /// </summary>
    public static OutcomeVerdict Classify(RequestCase current, int revision, string task, bool trainingCurrent)
    {
        if (current.State == CaseStates.Cancelled)
            return OutcomeVerdict.Cancelled;
        if (current.Revision != revision || current.DecisionId is null
            || current.State is not (CaseStates.Approved or CaseStates.Ready or CaseStates.Blocked))
            return OutcomeVerdict.Superseded;
        if (current.State == CaseStates.Blocked)
            return OutcomeVerdict.EvidenceExpired;
        return NeedsEvidence(current, task) && !trainingCurrent
            ? OutcomeVerdict.EvidenceExpired
            : OutcomeVerdict.Accept;
    }

    /// <summary>A case is ready when every required task has an accepted outcome, not when some ready results arrived.</summary>
    public static bool IsReady(IEnumerable<string> acceptedTasks)
    {
        var accepted = acceptedTasks.ToHashSet(StringComparer.Ordinal);
        return OnboardingTasks.Required.All(accepted.Contains);
    }
}
