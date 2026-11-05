namespace Elzsi.Api.Helpers;

public static class IndiaTime
{
    public static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5).AddMinutes(30));
}