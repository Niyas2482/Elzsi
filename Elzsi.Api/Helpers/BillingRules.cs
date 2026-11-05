using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class BillingRules
{
    public const int MaxLines = 100;

    /// The status of a posted bill, worked out from what has been paid.
    public static SupplierBillStatus StatusFromPaid(decimal paid, decimal total) =>
        paid <= 0 ? SupplierBillStatus.Posted
        : paid >= total ? SupplierBillStatus.Paid
        : SupplierBillStatus.PartiallyPaid;
}