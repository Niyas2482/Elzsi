namespace Elzsi.Api.Helpers;

public static class SiteReportRules
{
    public const int WindowDays = 7;           // a manager can report this many days back
    public const int MaxWorkforce = 100000;

    public static readonly string[] Weather = { "Clear", "Cloudy", "Rain", "Heavy rain", "Storm", "Hot", "Fog" };

    // Returns the correctly-cased name, or null if it is not in the list.
    public static string? NormalizeWeather(string? value) =>
        Weather.FirstOrDefault(w => string.Equals(w, value?.Trim(), StringComparison.OrdinalIgnoreCase));
}