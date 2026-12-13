using System.Text.RegularExpressions;

namespace ServiceMind.Eligibility;

public sealed record Decision(string Status, string Reason);

public static partial class RequestPolicy
{
    // A deliberately narrow fixture for the lab. Only an exact catalogue line can match.
    [GeneratedRegex(@"^Development database for ([1-9][0-9]?) days?\.?$", RegexOptions.IgnoreCase)]
    private static partial Regex CatalogueLine();

    public static Decision Evaluate(string ticket)
    {
        var match = CatalogueLine().Match(ticket.Trim());
        if (!match.Success)
            return new("manual-review", "Use one catalogue line with a duration. Free text cannot supply approval.");

        int days = int.Parse(match.Groups[1].Value);
        return days <= 7
            ? new("eligible", "Within the seven-day limit. A separate manager decision is still required.")
            : new("outside-policy", "Development databases are limited to seven days.");
    }
}
