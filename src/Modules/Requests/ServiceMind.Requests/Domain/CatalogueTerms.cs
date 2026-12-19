namespace ServiceMind.Requests.Domain;

/// <summary>The one catalogue item the Requests lab offers: a development database for one to seven days.</summary>
internal static class CatalogueTerms
{
    public const string Service = "database.dev";
    public const int MinimumDays = 1;
    public const int MaximumDays = 7;

    public static bool Allows(int days) => days is >= MinimumDays and <= MaximumDays;
}
