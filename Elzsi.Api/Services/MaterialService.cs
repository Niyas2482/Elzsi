using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class MaterialService : IMaterialService
{
    private readonly IMaterialRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly INumberSequenceService _numbers;

    public MaterialService(IMaterialRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, INumberSequenceService numbers)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _numbers = numbers;
    }

    private static MaterialDto Mark(MaterialDto m)
    {
        m.IsLowStock = m.MinimumStock > 0 && m.TotalStock < m.MinimumStock;
        return m;
    }

    // ---------- read ----------

    public async Task<PagedResult<MaterialDto>> ListAsync(MaterialListQuery q, CancellationToken ct)
    {
        var page = await _repo.SearchAsync(_access.Scope(), q, ct);
        foreach (var m in page.Items) Mark(m);
        return page;
    }

    public async Task<MaterialDetailDto> GetAsync(long id, CancellationToken ct)
    {
        var scope = _access.Scope();
        var dto = await _repo.GetDtoAsync(id, scope, ct) ?? throw new NotFoundException("Material not found.");
        return new MaterialDetailDto { Material = Mark(dto), Stock = await _repo.StockLevelsAsync(id, scope, ct) };
    }

    public Task<List<LowStockDto>> LowStockAsync(CancellationToken ct) => _repo.LowStockAsync(_access.Scope(), ct);

    // ---------- create / update ----------

    public async Task<MaterialDetailDto> CreateAsync(SaveMaterialDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.NameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A material named '{name}' already exists.");

        if (!await _repo.CategoryUsableAsync(orgId, dto.CategoryId, null, ct))
            throw new BusinessRuleException("The selected category does not exist or is switched off.");

        var decimals = await _repo.UnitDecimalsAsync(orgId, dto.UnitId, null, ct)
                       ?? throw new BusinessRuleException("The selected unit does not exist or is switched off.");
        CheckMinimum(dto.MinimumStock, decimals);

        var number = await _numbers.NextAsync(orgId, "MAT", ct);   // saved straight away, before the material is added

        var material = new Material
        {
            OrganizationId = orgId,
            MaterialCode = $"MAT-{number:D6}",
            Name = name,
            CategoryId = dto.CategoryId,
            UnitId = dto.UnitId,
            StandardUnitCost = dto.StandardUnitCost,
            MinimumStock = dto.MinimumStock,
            Description = dto.Description.ToNullIfBlank(),
            CreatedBy = _user.UserId
        };
        _repo.Add(material);
        await _repo.SaveAsync(ct);                       // the unique indexes are the final guard

        _audit.Record("MaterialCreated", "Material", material.Id, null, Snapshot(material));
        await _repo.SaveAsync(ct);

        return await GetAsync(material.Id, ct);
    }

    public async Task<MaterialDetailDto> UpdateAsync(long id, UpdateMaterialDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var material = await _repo.GetEntityAsync(id, orgId, ct) ?? throw new NotFoundException("Material not found.");

        var name = dto.Name.Trim();
        if (await _repo.NameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A material named '{name}' already exists.");

        if (!await _repo.CategoryUsableAsync(orgId, dto.CategoryId, material.CategoryId, ct))
            throw new BusinessRuleException("The selected category does not exist or is switched off.");

        var decimals = await _repo.UnitDecimalsAsync(orgId, dto.UnitId, material.UnitId, ct)
                       ?? throw new BusinessRuleException("The selected unit does not exist or is switched off.");

        // Once stock has moved in this unit, switching the unit would change what the history means.
        if (dto.UnitId != material.UnitId && await _repo.HasMovementsAsync(id, ct))
            throw new BusinessRuleException("This material already has stock movements, so its unit cannot change.");

        CheckMinimum(dto.MinimumStock, decimals);

        var old = Snapshot(material);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(material, dto.RowVersion);

        material.Name = name;
        material.CategoryId = dto.CategoryId;
        material.UnitId = dto.UnitId;
        material.StandardUnitCost = dto.StandardUnitCost;
        material.MinimumStock = dto.MinimumStock;
        material.Description = dto.Description.ToNullIfBlank();
        material.UpdatedAt = DateTime.UtcNow;
        material.UpdatedBy = _user.UserId;

        _audit.Record("MaterialUpdated", "Material", id, old, Snapshot(material));
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }

    public async Task SetActiveAsync(long id, bool active, CancellationToken ct)
    {
        var material = await _repo.GetEntityAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Material not found.");
        if (material.IsActive == active) return;

        if (!active && await _repo.HasStockAsync(id, ct))
            throw new BusinessRuleException("This material still has stock. Issue, transfer or adjust it to zero first.");

        material.IsActive = active;
        material.UpdatedAt = DateTime.UtcNow;
        material.UpdatedBy = _user.UserId;

        _audit.Record(active ? "MaterialActivated" : "MaterialDeactivated", "Material", id);
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    private static void CheckMinimum(decimal minimum, int unitDecimals)
    {
        if (!InventoryRules.ScaleOk(minimum, unitDecimals))
            throw new BusinessRuleException($"Minimum stock can have at most {unitDecimals} decimal place(s) for this unit.");
    }

    private static object Snapshot(Material m) => new
    {
        m.MaterialCode,
        m.Name,
        m.CategoryId,
        m.UnitId,
        m.StandardUnitCost,
        m.MinimumStock,
        m.Description,
        m.IsActive
    };
}