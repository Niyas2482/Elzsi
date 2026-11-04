namespace Elzsi.Api.Helpers;

public static class ValidationPatterns
{
    public const string Phone = @"^\+?[0-9]{7,15}$";
    public const string Gst = @"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$";
    public const string ProjectCode = @"^[A-Za-z0-9][A-Za-z0-9\-_/]{1,29}$";
}