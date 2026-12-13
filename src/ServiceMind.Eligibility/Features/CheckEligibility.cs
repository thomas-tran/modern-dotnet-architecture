using Sinew;

namespace ServiceMind.Eligibility;

[Access(Policy = "Requests.Review", Callers = CallerKinds.User)]
public sealed record CheckEligibility(string Ticket) : IQuery<Decision>;

public sealed class EligibilityHandler : IQueryHandler<CheckEligibility, Decision>
{
    public ValueTask<Decision> HandleAsync(CheckEligibility query, CancellationToken ct) =>
        new(RequestPolicy.Evaluate(query.Ticket));
}
