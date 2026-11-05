namespace Elzsi.Api.Helpers;

public static class FinanceRules
{
    public const int WindowDays = 30;                       // someone without finance.manage can enter this many days back
    public const decimal MaxAmount = 10_000_000_000m;       // fits decimal(18,2) with room to spare

    public static readonly string[] DefaultCategories =
    {
        "Materials", "Labour", "Subcontractors", "Equipment", "Transport",
        "Site overheads", "Utilities", "Permits and fees", "Other"
    };

    public static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}