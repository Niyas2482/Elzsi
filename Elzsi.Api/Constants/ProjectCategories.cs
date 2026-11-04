namespace Elzsi.Api.Constants;

public static class ProjectCategories
{
    public static readonly string[] All =
    {
        "Residential", "Commercial", "Industrial", "Infrastructure", "Institutional", "Renovation", "Other"
    };

    // Returns the correctly-cased name, or null if it is not in the list.
    public static string? Normalize(string? value) =>
        All.FirstOrDefault(c => string.Equals(c, value?.Trim(), StringComparison.OrdinalIgnoreCase));
}