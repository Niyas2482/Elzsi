using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class CatalogService : ICatalogService
{
    private readonly ICatalogRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;

    public CatalogService(ICatalogRepository repo, ICurrentUser user, IProjectAccessService access, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
    }

    // ================= units =================

    public Task<List<UnitDto>> UnitsAsync(bool includeInactive, CancellationToken ct) =>
        _repo.UnitsAsync(_user.OrganizationId, includeInactive && _user.IsAdmin, ct);

    public async Task<UnitDto> CreateUnitAsync(SaveUnitDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var code = dto.Code.Trim().ToLowerInvariant();

        if (await _repo.UnitCodeExistsAsync(orgId, code, null, ct))
            throw new ConflictException($"A unit with the code '{code}' already exists.");

        var unit = new UnitOfMeasure { OrganizationId = orgId, Code = code, Name = dto.Name.Trim(), DecimalPlaces = dto.DecimalPlaces };
        _repo.AddUnit(unit);
        await _repo.SaveAsync(ct);                       // the unique index is the final guard against duplicates

        _audit.Record("UnitCreated", "UnitOfMeasure", unit.Id, null, new { unit.Code, unit.Name, unit.DecimalPlaces });
        await _repo.SaveAsync(ct);
        return ToDto(unit);
    }

    public async Task<UnitDto> UpdateUnitAsync(long id, SaveUnitDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var unit = await _repo.GetUnitAsync(id, orgId, ct) ?? throw new NotFoundException("Unit not found.");

        var code = dto.Code.Trim().ToLowerInvariant();
        if (await _repo.UnitCodeExistsAsync(orgId, code, id, ct))
            throw new ConflictException($"A unit with the code '{code}' already exists.");

        // Changing the decimals of a unit in use could make existing quantities invalid.
        if (unit.DecimalPlaces != dto.DecimalPlaces && await _repo.UnitHasMaterialsAsync(id, activeOnly: false, ct))
            throw new BusinessRuleException("Materials already use this unit, so its decimal places cannot change.");

        var old = new { unit.Code, unit.Name, unit.DecimalPlaces };
        unit.Code = code;
        unit.Name = dto.Name.Trim();
        unit.DecimalPlaces = dto.DecimalPlaces;

        _audit.Record("UnitUpdated", "UnitOfMeasure", id, old, new { unit.Code, unit.Name, unit.DecimalPlaces });
        await _repo.SaveAsync(ct);
        return ToDto(unit);
    }

    public async Task SetUnitActiveAsync(long id, bool active, CancellationToken ct)
    {
        var unit = await _repo.GetUnitAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Unit not found.");
        if (unit.IsActive == active) return;

        if (!active && await _repo.UnitHasMaterialsAsync(id, activeOnly: true, ct))
            throw new BusinessRuleException("Active materials still use this unit.");

        unit.IsActive = active;
        _audit.Record(active ? "UnitActivated" : "UnitDeactivated", "UnitOfMeasure", id);
        await _repo.SaveAsync(ct);
    }

    private static UnitDto ToDto(UnitOfMeasure u) =>
        new() { Id = u.Id, Code = u.Code, Name = u.Name, DecimalPlaces = u.DecimalPlaces, IsActive = u.IsActive };

    // ================= categories =================

    public Task<List<CategoryDto>> CategoriesAsync(bool includeInactive, CancellationToken ct) =>
        _repo.CategoriesAsync(_user.OrganizationId, includeInactive && _user.IsAdmin, ct);

    public async Task<CategoryDto> CreateCategoryAsync(SaveCategoryDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.CategoryNameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A category named '{name}' already exists.");

        var category = new MaterialCategory { OrganizationId = orgId, Name = name };
        _repo.AddCategory(category);
        await _repo.SaveAsync(ct);

        _audit.Record("MaterialCategoryCreated", "MaterialCategory", category.Id, null, new { category.Name });
        await _repo.SaveAsync(ct);
        return new CategoryDto { Id = category.Id, Name = category.Name, IsActive = true, MaterialCount = 0 };
    }

    public async Task<CategoryDto> UpdateCategoryAsync(long id, SaveCategoryDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var category = await _repo.GetCategoryAsync(id, orgId, ct) ?? throw new NotFoundException("Category not found.");

        var name = dto.Name.Trim();
        if (await _repo.CategoryNameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A category named '{name}' already exists.");

        var oldName = category.Name;
        category.Name = name;
        _audit.Record("MaterialCategoryRenamed", "MaterialCategory", id, new { Name = oldName }, new { Name = name });
        await _repo.SaveAsync(ct);
        return new CategoryDto { Id = id, Name = name, IsActive = category.IsActive };
    }

    public async Task SetCategoryActiveAsync(long id, bool active, CancellationToken ct)
    {
        var category = await _repo.GetCategoryAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Category not found.");
        if (category.IsActive == active) return;

        if (!active && await _repo.CategoryHasMaterialsAsync(id, activeOnly: true, ct))
            throw new BusinessRuleException("Active materials still use this category.");

        category.IsActive = active;
        _audit.Record(active ? "MaterialCategoryActivated" : "MaterialCategoryDeactivated", "MaterialCategory", id);
        await _repo.SaveAsync(ct);
    }

    // ================= stores =================

    public Task<List<LocationDto>> LocationsAsync(bool includeInactive, CancellationToken ct) =>
        _repo.LocationsAsync(_access.Scope(), includeInactive && _user.IsAdmin, ct);

    public async Task<LocationDto> CreateLocationAsync(SaveLocationDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        long? projectId = null;
        if (dto.LocationType == LocationType.ProjectSite)
        {
            var project = await _access.GetProjectAsync(dto.ProjectId!.Value, track: false, ct);   // 404 if not found
            if (project.Status == ProjectStatus.Completed)
                throw new BusinessRuleException("A store cannot be added to a completed project.");
            projectId = project.Id;
        }

        if (await _repo.LocationNameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A store named '{name}' already exists.");

        var location = new InventoryLocation
        {
            OrganizationId = orgId,
            Name = name,
            LocationType = dto.LocationType,
            ProjectId = projectId,
            CreatedBy = _user.UserId
        };
        _repo.AddLocation(location);
        await _repo.SaveAsync(ct);

        _audit.Record("StockLocationCreated", "InventoryLocation", location.Id, null,
            new { location.Name, Type = location.LocationType.ToString(), location.ProjectId });
        await _repo.SaveAsync(ct);

        return await _repo.GetLocationDtoAsync(location.Id, orgId, ct) ?? throw new NotFoundException("Store not found.");
    }

    public async Task<LocationDto> UpdateLocationAsync(long id, SaveLocationDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var location = await _repo.GetLocationAsync(id, orgId, ct) ?? throw new NotFoundException("Store not found.");

        var name = dto.Name.Trim();
        if (await _repo.LocationNameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A store named '{name}' already exists.");

        // A store with history keeps its type and project, so old movements stay meaningful.
        var typeChanged = location.LocationType != dto.LocationType || location.ProjectId != dto.ProjectId;
        if (typeChanged)
        {
            if (await _repo.LocationHasMovementsAsync(id, ct))
                throw new BusinessRuleException("This store has stock history, so its type and project cannot change. You can rename it.");

            if (dto.LocationType == LocationType.ProjectSite)
                await _access.GetProjectAsync(dto.ProjectId!.Value, track: false, ct);
        }

        var old = new { location.Name, Type = location.LocationType.ToString(), location.ProjectId };
        location.Name = name;
        location.LocationType = dto.LocationType;
        location.ProjectId = dto.LocationType == LocationType.ProjectSite ? dto.ProjectId : null;

        _audit.Record("StockLocationUpdated", "InventoryLocation", id, old,
            new { location.Name, Type = location.LocationType.ToString(), location.ProjectId });
        await _repo.SaveAsync(ct);

        return await _repo.GetLocationDtoAsync(id, orgId, ct) ?? throw new NotFoundException("Store not found.");
    }

    public async Task SetLocationActiveAsync(long id, bool active, CancellationToken ct)
    {
        var location = await _repo.GetLocationAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Store not found.");
        if (location.IsActive == active) return;

        if (!active && await _repo.LocationHasStockAsync(id, ct))
            throw new BusinessRuleException("This store still holds stock. Move it out first.");

        location.IsActive = active;
        _audit.Record(active ? "StockLocationActivated" : "StockLocationDeactivated", "InventoryLocation", id);
        await _repo.SaveAsync(ct);
    }
}