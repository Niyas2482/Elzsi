using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

// The rules of stock. Every movement and the balances it changes are saved together in ONE save,
// so the ledger and the balances can never disagree.
public class StockService : IStockService
{
    private readonly IStockRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;

    public StockService(IStockRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
    }

    private sealed record Caps(bool Write, bool Adjust);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.InventoryWrite, ct),
        await _perms.HasAsync(Permissions.InventoryAdjust, ct));

    private static StockMovementDto Decorate(StockMovementDto m, Caps caps)
    {
        m.CanReverse = caps.Adjust && m.MovementType != MovementType.Reversal && !m.IsReversed && m.ReferenceType != "GoodsReceipt";
        return m;
    }

    // ---------- read ----------

    public async Task<PagedResult<StockBalanceDto>> BalancesAsync(BalanceListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);       // 404 if this project is not yours
        return await _repo.SearchBalancesAsync(_access.Scope(), q, ct);
    }

    public async Task<PagedResult<StockMovementDto>> MovementsAsync(MovementListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);

        var page = await _repo.SearchMovementsAsync(_access.Scope(), q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var m in page.Items) Decorate(m, caps);
        return page;
    }

    public async Task<StockMovementDto> GetMovementAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetMovementDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Stock movement not found.");
        return Decorate(dto, await GetCapsAsync(ct));
    }

    // ---------- post a movement ----------

    public async Task<MovementResult> CreateAsync(CreateMovementDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Write) throw new ForbiddenException();
        if (dto.MovementType == MovementType.Adjustment && !caps.Adjust)
            throw new ForbiddenException("Only a user with stock adjustment rights can post an adjustment.");
        if (!InventoryRules.IsPostable(dto.MovementType))
            throw new BusinessRuleException("Use the stock count or reverse option for this type.");

        var orgId = _user.OrganizationId;

        // The same request key again: return what was posted the first time, post nothing new.
        if (dto.IdempotencyKey.HasValue)
        {
            var existing = await _repo.GetByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
            if (existing is not null) return new MovementResult(Decorate(existing, caps), false);
        }

        var material = await LoadMaterialAsync(orgId, dto.MaterialId, ct);
        CheckQuantity(dto.Quantity, material);
        CheckDate(dto.TransactionDate, caps.Adjust);

        var problem = InventoryRules.CheckLocations(dto.MovementType, dto.SourceLocationId, dto.DestinationLocationId);
        if (problem is not null) throw new BusinessRuleException(problem);

        var locations = await LoadLocationsAsync(orgId, dto.SourceLocationId, dto.DestinationLocationId, requireActive: true, ct);
        locations.TryGetValue(dto.SourceLocationId ?? 0, out var source);
        locations.TryGetValue(dto.DestinationLocationId ?? 0, out var destination);

        await CheckAccessAsync(dto.MovementType, source, destination, ct);
        var projectId = await ResolveProjectAsync(dto.MovementType, dto.ProjectId, source, destination, ct);

        var reason = dto.Reason.ToNullIfBlank();
        if (dto.MovementType == MovementType.Adjustment && reason is null)
            throw new BusinessRuleException("Give a reason for the adjustment.");

        var movement = NewMovement(orgId, material, dto.MovementType, projectId, dto.SourceLocationId, dto.DestinationLocationId,
            dto.Quantity, dto.TransactionDate, dto.Reference.ToNullIfBlank(), reason, dto.IdempotencyKey);

        await PostAsync(movement, material.Name, locations, ct);

        _audit.Record($"Stock{dto.MovementType}", "StockMovement", movement.Id, null, Snapshot(movement, material, locations));
        await _repo.SaveAsync(ct);

        return new MovementResult(await GetMovementAsync(movement.Id, ct), true);
    }

    // ---------- undo a movement (never edit it) ----------

    public async Task<StockMovementDto> ReverseAsync(long id, ReverseMovementDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Adjust) throw new ForbiddenException("Only a user with stock adjustment rights can reverse a movement.");

        var orgId = _user.OrganizationId;
        var original = await _repo.GetMovementEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Stock movement not found.");

        if (original.ReferenceType == "GoodsReceipt")
            throw new BusinessRuleException("This stock came from a goods receipt. Cancel the goods receipt instead.");
        if (original.MovementType == MovementType.Reversal)
            throw new BusinessRuleException("A reversal cannot be reversed. Post a new movement instead.");
        if (await _repo.IsReversedAsync(id, ct))
            throw new ConflictException("This movement has already been reversed.");

        var material = await _repo.GetMaterialAsync(orgId, original.MaterialId, ct)
                       ?? throw new NotFoundException("Material not found.");
        var locations = await LoadLocationsAsync(orgId, original.SourceLocationId, original.DestinationLocationId, requireActive: false, ct);

        // The mirror image: what came in goes out, what went out comes back.
        var reversal = NewMovement(orgId, material, MovementType.Reversal, original.ProjectId,
            original.DestinationLocationId, original.SourceLocationId, original.Quantity,
            IndiaTime.Today, null, dto.Reason.Trim(), null);
        reversal.ReversesMovementId = original.Id;
        reversal.UnitCost = original.UnitCost;

        await PostAsync(reversal, material.Name, locations, ct);

        _audit.Record("StockMovementReversed", "StockMovement", reversal.Id,
            new { OriginalId = original.Id, Type = original.MovementType.ToString(), original.Quantity },
            new { Reason = reversal.Reason });
        await _repo.SaveAsync(ct);

        return await GetMovementAsync(reversal.Id, ct);
    }

    // ---------- stock count ----------

    public async Task<CountResultDto> CountAsync(StockCountDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Adjust) throw new ForbiddenException("Only a user with stock adjustment rights can post a stock count.");

        var orgId = _user.OrganizationId;

        if (dto.IdempotencyKey.HasValue)
        {
            var existing = await _repo.GetByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
            if (existing is not null)
                return new CountResultDto
                {
                    SystemQuantity = existing.SystemQuantity ?? 0,
                    CountedQuantity = existing.CountedQuantity ?? 0,
                    Movement = Decorate(existing, caps)
                };
        }

        var material = await LoadMaterialAsync(orgId, dto.MaterialId, ct);
        if (!InventoryRules.ScaleOk(dto.CountedQuantity, material.UnitDecimals))
            throw new BusinessRuleException($"{material.Name} is counted in {material.UnitCode}, which allows {material.UnitDecimals} decimal place(s).");

        var date = dto.TransactionDate ?? IndiaTime.Today;
        CheckDate(date, canOverride: true);

        var locations = await LoadLocationsAsync(orgId, dto.LocationId, null, requireActive: true, ct);

        var system = await _repo.BalanceQuantityAsync(material.Id, dto.LocationId, ct);
        var difference = dto.CountedQuantity - system;

        if (difference == 0)
            return new CountResultDto { NoDifference = true, SystemQuantity = system, CountedQuantity = dto.CountedQuantity };

        var surplus = difference > 0;
        var location = locations[dto.LocationId];
        long? projectId = location.LocationType == LocationType.ProjectSite ? location.ProjectId : null;

        var movement = NewMovement(orgId, material, MovementType.StockCount, projectId,
            surplus ? null : dto.LocationId, surplus ? dto.LocationId : null,
            Math.Abs(difference), date, null, dto.Reason.ToNullIfBlank() ?? "Stock count", dto.IdempotencyKey);
        movement.CountedQuantity = dto.CountedQuantity;
        movement.SystemQuantity = system;

        await PostAsync(movement, material.Name, locations, ct);

        _audit.Record("StockCounted", "StockMovement", movement.Id, new { System = system },
            new { Counted = dto.CountedQuantity, Difference = difference, Location = location.Name });
        await _repo.SaveAsync(ct);

        return new CountResultDto
        {
            SystemQuantity = system,
            CountedQuantity = dto.CountedQuantity,
            Movement = await GetMovementAsync(movement.Id, ct)
        };
    }

    // =============== the heart: apply a movement to the balances ===============

    private async Task PostAsync(StockMovement m, string materialName, IReadOnlyDictionary<long, LocationInfo> locations, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        if (m.SourceLocationId is long from)
        {
            var balance = await _repo.GetBalanceAsync(m.MaterialId, from, ct);
            var have = balance?.QuantityOnHand ?? 0m;

            // Stock may never go negative. The database also refuses it, so even a race cannot break this.
            if (balance is null || have < m.Quantity)
                throw new BusinessRuleException(
                    $"Not enough {materialName} at {locations[from].Name}: {have:0.###} available, {m.Quantity:0.###} needed.");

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
        try
        {
            // Movement and balances are saved together: all of it or none of it.
            // If another person changed the same balance a moment ago, the save fails with 409.
            await _repo.SaveAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException("Another stock change happened at the same moment. Please try again.");
        }
    }

    // ---------- private rules ----------

    private async Task<MaterialInfo> LoadMaterialAsync(long orgId, long id, CancellationToken ct)
    {
        var material = await _repo.GetMaterialAsync(orgId, id, ct)
                       ?? throw new BusinessRuleException("The selected material does not exist.");
        if (!material.IsActive) throw new BusinessRuleException("The selected material is switched off.");
        return material;
    }

    private async Task<Dictionary<long, LocationInfo>> LoadLocationsAsync(long orgId, long? sourceId, long? destinationId, bool requireActive, CancellationToken ct)
    {
        var ids = new[] { sourceId, destinationId }.Where(x => x.HasValue).Select(x => x!.Value).Distinct().ToList();
        var found = await _repo.GetLocationsAsync(orgId, ids, ct);

        foreach (var id in ids)
        {
            if (!found.TryGetValue(id, out var loc)) throw new BusinessRuleException("The selected location does not exist.");
            if (requireActive && !loc.IsActive) throw new BusinessRuleException($"The store '{loc.Name}' is switched off.");
        }
        return found;
    }

    private static void CheckQuantity(decimal quantity, MaterialInfo material)
    {
        if (quantity <= 0) throw new BusinessRuleException("Quantity must be more than zero.");
        if (!InventoryRules.ScaleOk(quantity, material.UnitDecimals))
            throw new BusinessRuleException($"{material.Name} is counted in {material.UnitCode}, which allows {material.UnitDecimals} decimal place(s).");
    }

    private static void CheckDate(DateOnly date, bool canOverride)
    {
        var today = IndiaTime.Today;
        if (date > today) throw new BusinessRuleException("A movement cannot be dated in the future.");
        if (!canOverride && today.DayNumber - date.DayNumber > InventoryRules.WindowDays)
            throw new ForbiddenException($"Stock movements older than {InventoryRules.WindowDays} days can only be entered by an admin.");
    }

    // A manager works through his own project stores. A warehouse is only the other side of a transfer.
    private async Task CheckAccessAsync(MovementType type, LocationInfo? source, LocationInfo? destination, CancellationToken ct)
    {
        if (_user.IsAdmin) return;

        var mine = await _repo.ListIdsAsync(_access.ScopedProjectIds(), ct);

        foreach (var l in new[] { source, destination })
            if (l is { LocationType: LocationType.ProjectSite } && !(l.ProjectId.HasValue && mine.Contains(l.ProjectId.Value)))
                throw new NotFoundException("Location not found.");       // another manager's store does not exist for him

        var usesWarehouse = source is { LocationType: LocationType.Warehouse } || destination is { LocationType: LocationType.Warehouse };
        var bothWarehouses = source is { LocationType: LocationType.Warehouse } && destination is { LocationType: LocationType.Warehouse };

        if (usesWarehouse && (type != MovementType.Transfer || bothWarehouses))
            throw new ForbiddenException("You can move stock between a warehouse and your own project store, or work inside your own store. Ask an admin for anything else in the warehouse.");
    }

    // Works out which project a movement belongs to, and checks the project rules.
    private async Task<long?> ResolveProjectAsync(MovementType type, long? requested, LocationInfo? source, LocationInfo? destination, CancellationToken ct)
    {
        var siteProjects = new[] { source, destination }
            .Where(l => l is { LocationType: LocationType.ProjectSite })
            .Select(l => l!.ProjectId!.Value)
            .Distinct()
            .ToList();

        Project? project = null;
        if (requested.HasValue) project = await _access.GetProjectAsync(requested.Value, track: false, ct);   // 404 if not yours

        var projectId = requested;

        if (type == MovementType.Issue)
        {
            projectId ??= siteProjects.Count == 1 ? siteProjects[0] : null;
            if (projectId is null) throw new BusinessRuleException("Choose the project the material is issued to.");
            if (siteProjects.Count == 1 && siteProjects[0] != projectId)
                throw new BusinessRuleException("The project must be the project of the store the material is issued from.");

            project ??= await _access.GetProjectAsync(projectId.Value, track: false, ct);
            if (project.Status == ProjectStatus.Completed)
                throw new BusinessRuleException("The project is completed, so material cannot be issued to it.");
        }
        else if (siteProjects.Count == 1)
        {
            if (projectId.HasValue && projectId != siteProjects[0])
                throw new BusinessRuleException("The project must be the project of the store.");
            projectId = siteProjects[0];
        }
        else if (siteProjects.Count > 1)
        {
            projectId = null;                       // between stores of different projects: no single project
        }

        return projectId;
    }

    private StockMovement NewMovement(long orgId, MaterialInfo material, MovementType type, long? projectId,
        long? sourceId, long? destinationId, decimal quantity, DateOnly date, string? reference, string? reason, Guid? key) => new()
        {
            OrganizationId = orgId,
            MaterialId = material.Id,
            ProjectId = projectId,
            SourceLocationId = sourceId,
            DestinationLocationId = destinationId,
            MovementType = type,
            Quantity = quantity,
            UnitId = material.UnitId,
            UnitCost = material.StandardUnitCost,
            TransactionDate = date,
            PostedAt = DateTime.UtcNow,
            Reference = reference,
            Reason = reason,
            IdempotencyKey = key,
            CreatedBy = _user.UserId
        };

    private static object Snapshot(StockMovement m, MaterialInfo material, IReadOnlyDictionary<long, LocationInfo> locations) => new
    {
        material.Code,
        Material = material.Name,
        Type = m.MovementType.ToString(),
        m.Quantity,
        From = m.SourceLocationId is long s ? locations[s].Name : null,
        To = m.DestinationLocationId is long d ? locations[d].Name : null,
        Date = m.TransactionDate.ToString("yyyy-MM-dd"),
        m.Reference,
        m.Reason
    };
}