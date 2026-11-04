using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Inventory;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

[ApiController]
[Route("api/materials")]
[Authorize(Policy = Permissions.InventoryRead)]
public class MaterialsController : ControllerBase
{
    private readonly IMaterialService _materials;

    public MaterialsController(IMaterialService materials) => _materials = materials;

    [HttpGet]
    public async Task<ActionResult<PagedResult<MaterialDto>>> List([FromQuery] MaterialListQuery q, CancellationToken ct)
        => Ok(await _materials.ListAsync(q, ct));

    // Must stay above {id:long} so "low-stock" is not read as an id.
    [HttpGet("low-stock")]
    public async Task<ActionResult<List<LowStockDto>>> LowStock(CancellationToken ct)
        => Ok(await _materials.LowStockAsync(ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<MaterialDetailDto>> Get(long id, CancellationToken ct)
        => Ok(await _materials.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<MaterialDetailDto>> Create(SaveMaterialDto dto, CancellationToken ct)
    {
        var created = await _materials.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Material.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<ActionResult<MaterialDetailDto>> Update(long id, UpdateMaterialDto dto, CancellationToken ct)
        => Ok(await _materials.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _materials.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.InventoryMaster)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _materials.SetActiveAsync(id, true, ct);
        return NoContent();
    }
}