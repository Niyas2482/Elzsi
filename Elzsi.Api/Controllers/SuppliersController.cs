using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// purchasing.read gets you in. Changing suppliers needs purchasing.manage.
[ApiController]
[Route("api/suppliers")]
[Authorize(Policy = Permissions.PurchasingRead)]
public class SuppliersController : ControllerBase
{
    private readonly ISupplierService _suppliers;

    public SuppliersController(ISupplierService suppliers) => _suppliers = suppliers;

    [HttpGet]
    public async Task<ActionResult<PagedResult<SupplierDto>>> List([FromQuery] SupplierListQuery q, CancellationToken ct)
        => Ok(await _suppliers.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<SupplierDto>> Get(long id, CancellationToken ct)
        => Ok(await _suppliers.GetAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<ActionResult<SupplierDto>> Create(SaveSupplierDto dto, CancellationToken ct)
    {
        var created = await _suppliers.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<ActionResult<SupplierDto>> Update(long id, SaveSupplierDto dto, CancellationToken ct)
        => Ok(await _suppliers.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/deactivate")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<IActionResult> Deactivate(long id, CancellationToken ct)
    {
        await _suppliers.SetActiveAsync(id, false, ct);
        return NoContent();
    }

    [HttpPost("{id:long}/activate")]
    [Authorize(Policy = Permissions.PurchasingManage)]
    public async Task<IActionResult> Activate(long id, CancellationToken ct)
    {
        await _suppliers.SetActiveAsync(id, true, ct);
        return NoContent();
    }
}