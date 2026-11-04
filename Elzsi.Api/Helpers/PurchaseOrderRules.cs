using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class PurchaseOrderRules
{
    /// The status an open order should have, worked out from what has been accepted so far.
    /// Draft, Closed and Cancelled orders never change by themselves.
    public static PurchaseOrderStatus StatusFromLines(IEnumerable<(decimal Ordered, decimal Accepted)> lines, PurchaseOrderStatus current)
    {
        if (current is not (PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived or PurchaseOrderStatus.Received))
            return current;

        var list = lines.ToList();
        if (list.Count > 0 && list.All(l => l.Accepted >= l.Ordered)) return PurchaseOrderStatus.Received;
        if (list.Any(l => l.Accepted > 0)) return PurchaseOrderStatus.PartiallyReceived;
        return PurchaseOrderStatus.Approved;
    }

    public static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}