using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Elzsi.Api.Controllers;

// Every endpoint needs contracts.read to get in. The service then checks the exact permission
// for each action (write, progress, approve) and the user's project scope.
[ApiController]
[Route("api/subcontract-contracts")]
[Authorize(Policy = Permissions.ContractsRead)]
public class ContractsController : ControllerBase
{
    private readonly IContractService _contracts;

    public ContractsController(IContractService contracts) => _contracts = contracts;

    [HttpGet]
    public async Task<ActionResult<PagedResult<ContractDto>>> List([FromQuery] ContractListQuery q, CancellationToken ct)
        => Ok(await _contracts.ListAsync(q, ct));

    [HttpGet("{id:long}")]
    public async Task<ActionResult<ContractDto>> Get(long id, CancellationToken ct)
        => Ok(await _contracts.GetAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<ContractDto>> Create(CreateContractDto dto, CancellationToken ct)
    {
        var created = await _contracts.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:long}")]
    public async Task<ActionResult<ContractDto>> Update(long id, UpdateContractDto dto, CancellationToken ct)
        => Ok(await _contracts.UpdateAsync(id, dto, ct));

    [HttpPost("{id:long}/status")]
    public async Task<ActionResult<ContractDto>> ChangeStatus(long id, ChangeContractStatusDto dto, CancellationToken ct)
        => Ok(await _contracts.ChangeStatusAsync(id, dto, ct));

    [HttpPost("{id:long}/progress")]
    public async Task<ActionResult<ContractDto>> UpdateCompletion(long id, UpdateCompletionDto dto, CancellationToken ct)
        => Ok(await _contracts.UpdateCompletionAsync(id, dto, ct));

    [HttpGet("{id:long}/variations")]
    public async Task<ActionResult<List<VariationDto>>> Variations(long id, CancellationToken ct)
        => Ok(await _contracts.VariationsAsync(id, ct));

    [HttpPost("{id:long}/variations")]
    public async Task<ActionResult<VariationDto>> Propose(long id, ProposeVariationDto dto, CancellationToken ct)
        => Created($"/api/subcontract-contracts/{id}/variations", await _contracts.ProposeVariationAsync(id, dto, ct));

    [HttpPost("{id:long}/variations/{variationId:long}/approve")]
    public async Task<ActionResult<VariationDto>> Approve(long id, long variationId, ApproveVariationDto dto, CancellationToken ct)
        => Ok(await _contracts.ApproveVariationAsync(id, variationId, dto, ct));

    [HttpPost("{id:long}/variations/{variationId:long}/reject")]
    public async Task<ActionResult<VariationDto>> Reject(long id, long variationId, RejectVariationDto dto, CancellationToken ct)
        => Ok(await _contracts.RejectVariationAsync(id, variationId, dto, ct));
}