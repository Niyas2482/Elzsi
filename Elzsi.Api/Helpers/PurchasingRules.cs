namespace Elzsi.Api.Helpers;

public static class PurchasingRules
{
    public const int MaxLines = 100;
    public const decimal MaxQuantity = 1_000_000_000m;
    public const decimal MaxPrice = 1_000_000_000m;

    public const string PhonePattern = @"^\+?[0-9]{7,15}$";
    public const string GstPattern = @"^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$";
    public const string PanPattern = @"^[A-Z]{5}[0-9]{4}[A-Z]$";

    public static decimal Round2(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// Amount, GST and total of one line, each rounded to 2 decimals. Header totals are the sum of the lines.
    public static (decimal Amount, decimal Tax, decimal Total) LineAmounts(decimal quantity, decimal unitPrice, decimal taxPercent)
    {
        var amount = Round2(quantity * unitPrice);
        var tax = Round2(amount * taxPercent / 100m);
        return (amount, tax, amount + tax);
    }
}