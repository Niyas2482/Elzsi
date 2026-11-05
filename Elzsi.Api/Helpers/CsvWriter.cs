using System.Globalization;

namespace Elzsi.Api.Helpers;

public static class CsvWriter
{
    public static string Cell(object? value)
    {
        var text = value switch
        {
            null => "",
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString() ?? ""
        };

        // A text cell that starts with = + - @ could run as a formula in Excel, so it gets a leading quote.
        if (value is string && text.Length > 0 && "=+-@\t\r".Contains(text[0])) text = "'" + text;

        if (text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
            text = "\"" + text.Replace("\"", "\"\"") + "\"";
        return text;
    }

    public static string Row(params object?[] cells) => string.Join(",", cells.Select(Cell));
}