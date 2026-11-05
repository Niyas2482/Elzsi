using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class InventoryRules
{
    public const int WindowDays = 7;                   // a manager can post this many days back
    public const decimal MaxQuantity = 1_000_000_000m;

    /// Receipt, issue, transfer, return and adjustment are posted directly. Count and reversal have their own endpoints.
    public static bool IsPostable(MovementType t) =>
        t is MovementType.Receipt or MovementType.Issue or MovementType.Transfer or MovementType.Return or MovementType.Adjustment;

    /// True when the value has no more decimals than the unit allows.
    public static bool ScaleOk(decimal value, int places) =>
        Math.Round(value, places, MidpointRounding.AwayFromZero) == value;

    /// Which locations each movement type needs. Returns an error message, or null when it is fine.
    public static string? CheckLocations(MovementType type, long? source, long? destination)
    {
        switch (type)
        {
            case MovementType.Receipt:
            case MovementType.Return:
                return source is null && destination is not null ? null : "Choose only the location the stock goes into.";

            case MovementType.Issue:
                return source is not null && destination is null ? null : "Choose only the location the stock is issued from.";

            case MovementType.Transfer:
                if (source is null || destination is null) return "Choose both the location the stock leaves and the location it goes to.";
                return source == destination ? "The two locations must be different." : null;

            case MovementType.Adjustment:
                return (source is null) != (destination is null)
                    ? null
                    : "Choose one location: the destination for a surplus, the source for a shortage.";

            default:
                return "This movement type cannot be posted here.";
        }
    }
}