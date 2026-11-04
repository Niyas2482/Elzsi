using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class TradeRepository : ITradeRepository
{
    private readonly AppDbContext _db;

    public TradeRepository(AppDbContext db) => _db = db;

    public Task<List<TradeDto>> ListAsync(long orgId, bool includeInactive, CancellationToken ct) =>
        _db.WorkerTrades.AsNoTracking()
            .Where(t => t.OrganizationId == orgId && (includeInactive || t.IsActive))
            .OrderBy(t => t.Name)
            .Select(t => new TradeDto
            {
                Id = t.Id,
                Name = t.Name,
                IsActive = t.IsActive,
                WorkerCount = _db.Workers.Count(w => w.TradeId == t.Id && w.Status != WorkerStatus.Left)
            })
            .ToListAsync(ct);

    public Task<WorkerTrade?> GetAsync(long id, long orgId, CancellationToken ct) =>
        _db.WorkerTrades.FirstOrDefaultAsync(t => t.Id == id && t.OrganizationId == orgId, ct);

    public Task<bool> NameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.WorkerTrades.AnyAsync(t => t.OrganizationId == orgId && t.Name == name && (excludeId == null || t.Id != excludeId), ct);

    public Task<int> WorkerCountAsync(long tradeId, CancellationToken ct) =>
        _db.Workers.CountAsync(w => w.TradeId == tradeId && w.Status != WorkerStatus.Left, ct);

    public Task<bool> HasWorkersAsync(long tradeId, CancellationToken ct) =>
        _db.Workers.AnyAsync(w => w.TradeId == tradeId && w.Status != WorkerStatus.Left, ct);

    public void Add(WorkerTrade trade) => _db.WorkerTrades.Add(trade);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}