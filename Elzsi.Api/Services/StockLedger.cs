using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class StockLedger : IStockLedger
{
    private readonly IStockRepository _repo;

    public StockLedger(IStockRepository repo) => _repo = repo;

    public async Task ApplyAsync(StockMovement m, string materialName, string? sourceName, string? destinationName, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        if (m.SourceLocationId is long from)
        {
            var balance = await _repo.GetBalanceAsync(m.MaterialId, from, ct);
            var have = balance?.QuantityOnHand ?? 0m;

            // Stock may never go negative. The database also refuses it, so even a race cannot break this.
            if (balance is null || have < m.Quantity)
                throw new BusinessRuleException(
                    $"Not enough {materialName} at {sourceName ?? "the store"}: {have:0.###} available, {m.Quantity:0.###} needed. " +
                    "The stock may already have been used.");

            balance.QuantityOnHand -= m.Quantity;
            balance.UpdatedAt = now;
        }

        if (m.DestinationLocationId is long to)
        {
            var balance = await _repo.GetBalanceAsync(m.MaterialId, to, ct);
            if (balance is null)
                _repo.AddBalance(new StockBalance
                {
                    OrganizationId = m.OrganizationId,
                    MaterialId = m.MaterialId,
                    LocationId = to,
                    QuantityOnHand = m.Quantity,
                    UpdatedAt = now
                });
            else
            {
                balance.QuantityOnHand += m.Quantity;
                balance.UpdatedAt = now;
            }
        }

        _repo.AddMovement(m);
    }
}