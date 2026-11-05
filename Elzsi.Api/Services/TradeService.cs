using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class TradeService : ITradeService
{
    private readonly ITradeRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public TradeService(ITradeRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    // Only admins can see switched-off trades.
    public Task<List<TradeDto>> ListAsync(bool includeInactive, CancellationToken ct) =>
        _repo.ListAsync(_user.OrganizationId, includeInactive && _user.IsAdmin, ct);

    public async Task<TradeDto> CreateAsync(SaveTradeDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.NameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A trade named '{name}' already exists.");

        var trade = new WorkerTrade { OrganizationId = orgId, Name = name };
        _repo.Add(trade);
        await _repo.SaveAsync(ct);               // the unique index is the final guard against duplicates

        _audit.Record("TradeCreated", "WorkerTrade", trade.Id, null, new { trade.Name });
        await _repo.SaveAsync(ct);

        return new TradeDto { Id = trade.Id, Name = trade.Name, IsActive = true, WorkerCount = 0 };
    }

    public async Task<TradeDto> UpdateAsync(long id, SaveTradeDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var trade = await _repo.GetAsync(id, orgId, ct) ?? throw new NotFoundException("Trade not found.");

        var name = dto.Name.Trim();
        if (await _repo.NameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A trade named '{name}' already exists.");

        var oldName = trade.Name;
        trade.Name = name;
        _audit.Record("TradeRenamed", "WorkerTrade", id, new { Name = oldName }, new { Name = name });
        await _repo.SaveAsync(ct);

        return new TradeDto { Id = id, Name = name, IsActive = trade.IsActive, WorkerCount = await _repo.WorkerCountAsync(id, ct) };
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var trade = await _repo.GetAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Trade not found.");

        if (trade.IsActive == active) return;

        if (!active && await _repo.HasWorkersAsync(id, ct))
            throw new BusinessRuleException("Workers are still using this trade. Change their trade first.");

        trade.IsActive = active;
        _audit.Record(active ? "TradeActivated" : "TradeDeactivated", "WorkerTrade", id);
        await _repo.SaveAsync(ct);
    }
}