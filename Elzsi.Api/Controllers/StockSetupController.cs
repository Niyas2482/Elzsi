using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Units, categories and stores. Everyone with inventory.read can look; inventory.master can change.
[ApiController]
[Route("api")]
[Authorize(Policy = Permissions.InventoryRead)]
public class StockSetupController : ControllerBase
{
    private readonly ICatalogService _catalog;

    public StockSetupController(ICatalogService catalog) => _catalog = catalog;

    // ----- units -----

    [HttpGet("units")]
    public async Task<ActionResult<List<UnitDto>>> Units([FromQuery] bool includeInactive, CancellationToken ct)
        => Ok(await _catalog.UnitsAsync(includeInactive, ct));

    [HttpPost("units")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<UnitDto>> CreateUnit(SaveUnitDto dto, CancellationToken ct)
        => Created("/api/units", await _catalog.CreateUnitAsync(dto, ct));

    [HttpPut("units/{id:long}")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<UnitDto>> UpdateUnit(long id, SaveUnitDto dto, CancellationToken ct)
        => Ok(await _catalog.UpdateUnitAsync(id, dto, ct));

    [HttpPost("units/{id:long}/deactivate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> DeactivateUnit(long id, CancellationToken ct)
    {
        await _catalog.SetUnitActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("units/{id:long}/activate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> ActivateUnit(long id, CancellationToken ct)
    {
        await _catalog.SetUnitActiveAsync(id, true, ct);
        return NoContent();
    }

    // ----- categories -----

    [HttpGet("material-categories")]
    public async Task<ActionResult<List<CategoryDto>>> Categories([FromQuery] bool includeInactive, CancellationToken ct)
        => Ok(await _catalog.CategoriesAsync(includeInactive, ct));

    [HttpPost("material-categories")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<CategoryDto>> CreateCategory(SaveCategoryDto dto, CancellationToken ct)
        => Created("/api/material-categories", await _catalog.CreateCategoryAsync(dto, ct));

    [HttpPut("material-categories/{id:long}")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<CategoryDto>> UpdateCategory(long id, SaveCategoryDto dto, CancellationToken ct)
        => Ok(await _catalog.UpdateCategoryAsync(id, dto, ct));

    [HttpPost("material-categories/{id:long}/deactivate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> DeactivateCategory(long id, CancellationToken ct)
    {
        await _catalog.SetCategoryActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("material-categories/{id:long}/activate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> ActivateCategory(long id, CancellationToken ct)
    {
        await _catalog.SetCategoryActiveAsync(id, true, ct);
        return NoContent();
    }

    // ----- stores -----

    [HttpGet("inventory-locations")]
    public async Task<ActionResult<List<LocationDto>>> Locations([FromQuery] bool includeInactive, CancellationToken ct)
        => Ok(await _catalog.LocationsAsync(includeInactive, ct));

    [HttpPost("inventory-locations")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<LocationDto>> CreateLocation(SaveLocationDto dto, CancellationToken ct)
        => Created("/api/inventory-locations", await _catalog.CreateLocationAsync(dto, ct));

    [HttpPut("inventory-locations/{id:long}")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<LocationDto>> UpdateLocation(long id, SaveLocationDto dto, CancellationToken ct)
        => Ok(await _catalog.UpdateLocationAsync(id, dto, ct));

    [HttpPost("inventory-locations/{id:long}/deactivate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> DeactivateLocation(long id, CancellationToken ct)
    {
        await _catalog.SetLocationActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("inventory-locations/{id:long}/activate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> ActivateLocation(long id, CancellationToken ct)
    {
        await _catalog.SetLocationActiveAsync(id, true, ct);
        return NoContent();
    }
}