namespace Elzsi.Api.Helpers;

public static class TextExtensions
{
    public static string? ToNullIfBlank(this string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}