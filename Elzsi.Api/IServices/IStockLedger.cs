using Elzsi.Api.Entities;

namespace Elzsi.Api.IServices;

// Adds a stock movement and changes the balances it touches, WITHOUT saving.
// The caller saves, so a goods receipt and its stock are stored together or not at all.
public interface IStockLedger
{
    /// Throws a business-rule error when the stock would go negative.
    Task ApplyAsync(StockMovement movement, string materialName, string? sourceName, string? destinationName, CancellationToken ct);
}