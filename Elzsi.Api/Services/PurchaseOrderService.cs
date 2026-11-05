using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class PurchaseOrderService : IPurchaseOrderService
{
    private readonly IPurchaseOrderRepository _repo;
    private readonly IProcurementRepository _procurement;
    private readonly ISupplierRepository _suppliers;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public PurchaseOrderService(IPurchaseOrderRepository repo, IProcurementRepository procurement, ISupplierRepository suppliers,
        ICurrentUser user, IProjectAccessService access, IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _procurement = procurement;
        _suppliers = suppliers;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private sealed record Caps(bool Manage, bool Approve, bool Receive);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.PurchasingManage, ct),
        await _perms.HasAsync(Permissions.PurchasingApprove, ct),
        await _perms.HasAsync(Permissions.PurchasingReceive, ct));

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static void Decorate(PurchaseOrderDto d, Caps caps)
    {
        d.IsOverdue = d.ExpectedDeliveryDate.HasValue && d.ExpectedDeliveryDate.Value < IndiaTime.Today
                      && d.Status is PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived;

        var open = !d.ProjectCompleted;
        var draft = d.Status == PurchaseOrderStatus.Draft;
        var inDelivery = d.Status is PurchaseOrderStatus.Approved or PurchaseOrderStatus.PartiallyReceived;

        d.CanEdit = caps.Manage && draft && open;
        d.CanDiscard = caps.Manage && draft;
        d.CanApprove = caps.Approve && draft && open;
        d.CanCancel = caps.Approve && (draft || d.Status == PurchaseOrderStatus.Approved) && d.ReceiptCount == 0;
        d.CanClose = caps.Approve && (d.Status == PurchaseOrderStatus.PartiallyReceived
                                      || (d.Status == PurchaseOrderStatus.Approved && d.ReceiptCount > 0));
        d.CanReceive = caps.Receive && inDelivery && open;

        // Site managers see quantities, not prices.
        if (!caps.Manage)
        {
            d.PricesHidden = true;
            d.SubTotal = d.TaxTotal = d.GrandTotal = 0m;
            foreach (var l in d.Lines)
            {
                l.UnitPrice = 0m; l.TaxPercent = 0m; l.LineAmount = 0m; l.TaxAmount = 0m; l.LineTotal = 0m;
            }
        }
    }

    // ---------- read ----------

    public async Task<PagedResult<PurchaseOrderDto>> ListAsync(PurchaseOrderListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var page = await _repo.SearchAsync(_access.Scope(), q, ct);
        var caps = await GetCapsAsync(ct);
        foreach (var o in page.Items) Decorate(o, caps);
        return page;
    }

    public async Task<PurchaseOrderDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Purchase order not found.");
        Decorate(dto, await GetCapsAsync(ct));
        return dto;
    }

    // How much of each request line is requested, already on orders, and still free to order.
    public async Task<List<OrderingLineDto>> RemainingAsync(long requestId, CancellationToken ct)
    {
        var request = await _procurement.GetRequestDtoAsync(requestId, _access.Scope(), ct)
                      ?? throw new NotFoundException("Purchase request not found.");
        var committed = await _repo.CommittedAsync(requestId, null, ct);

        return request.Lines.Select(l =>
        {
            var c = committed.GetValueOrDefault(l.Id);
            return new OrderingLineDto
            {
                PurchaseRequestLineId = l.Id,
                MaterialId = l.MaterialId,
                MaterialCode = l.MaterialCode,
                MaterialName = l.MaterialName,
                UnitCode = l.UnitCode,
                UnitDecimals = l.UnitDecimals,
                RequestedQuantity = l.Quantity,
                CommittedQuantity = c,
                RemainingQuantity = Math.Max(0m, l.Quantity - c)
            };
        }).ToList();
    }

    // ---------- create / edit ----------

    public async Task<PurchaseOrderDto> CreateAsync(long requestId, CreatePurchaseOrderDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Manage) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var scope = _access.Scope();
        var request = await _procurement.GetRequestEntityAsync(requestId, scope, withLines: true, ct)
                      ?? throw new NotFoundException("Purchase request not found.");

        if (request.Status is not (PurchaseRequestStatus.Approved or PurchaseRequestStatus.Ordered))
            throw new BusinessRuleException($"Orders can only be placed for an approved request. This one is {request.Status}.");
        await EnsureProjectOpenAsync(request.ProjectId, ct);

        var supplier = await _suppliers.GetEntityAsync(dto.SupplierId, orgId, ct)
                       ?? throw new BusinessRuleException("The selected supplier does not exist.");
        if (!supplier.IsActive) throw new BusinessRuleException($"{supplier.Name} is switched off.");

        Quotation? quotation = null;
        if (dto.QuotationId.HasValue)
        {
            quotation = await _procurement.GetQuotationEntityAsync(dto.QuotationId.Value, scope, withLines: true, ct)
                        ?? throw new BusinessRuleException("The selected quotation does not exist.");
            if (quotation.PurchaseRequestId != request.Id)
                throw new BusinessRuleException("That quotation belongs to a different purchase request.");
            if (quotation.SupplierId != supplier.Id)
                throw new BusinessRuleException("That quotation was given by a different supplier.");
            if (quotation.ValidUntil.HasValue && quotation.ValidUntil.Value < IndiaTime.Today)
                throw new BusinessRuleException($"That quotation expired on {quotation.ValidUntil.Value:dd MMM yyyy}. Ask the supplier for a new one.");
        }

        var committed = await _repo.CommittedAsync(request.Id, null, ct);
        var lines = await BuildLinesAsync(orgId, request, dto.Lines, quotation, committed, ct);

        // The number is saved straight away, so it is taken before anything below is changed.
        var number = await _numbers.NextAsync(orgId, "PO", ct);

        var now = DateTime.UtcNow;
        var order = new PurchaseOrder
        {
            OrganizationId = orgId,
            PoNumber = $"PO-{number:D6}",
            PurchaseRequestId = request.Id,
            ProjectId = request.ProjectId,
            SupplierId = supplier.Id,
            QuotationId = quotation?.Id,
            OrderDate = IndiaTime.Today,
            ExpectedDeliveryDate = dto.ExpectedDeliveryDate,
            PaymentTermsDays = dto.PaymentTermsDays,
            Notes = Clean(dto.Notes),
            Status = PurchaseOrderStatus.Draft,
            CreatedBy = _user.UserId,
            Lines = lines
        };

        // Touching the request makes two admins ordering the same quantity at the same moment collide: one gets a 409.
        if (request.Status == PurchaseRequestStatus.Approved) request.Status = PurchaseRequestStatus.Ordered;
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        _repo.Add(order);
        await _repo.SaveAsync(ct);

        _audit.Record("PurchaseOrderCreated", "PurchaseOrder", order.Id, null,
            new { order.PoNumber, request.PrNumber, Supplier = supplier.Name, Lines = lines.Count, FromQuotation = quotation?.QuotationNumber });
        await _repo.SaveAsync(ct);
        return await GetAsync(order.Id, ct);
    }

    public async Task<PurchaseOrderDto> UpdateAsync(long id, UpdatePurchaseOrderDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Manage) throw new ForbiddenException();

        var order = await LoadAsync(id, withLines: true, ct);
        if (order.Status != PurchaseOrderStatus.Draft)
            throw new BusinessRuleException($"Only a draft order can be edited. This one is {order.Status}.");
        await EnsureProjectOpenAsync(order.ProjectId, ct);

        var request = await _procurement.GetRequestEntityAsync(order.PurchaseRequestId, _access.Scope(), withLines: true, ct)
                      ?? throw new NotFoundException("Purchase request not found.");

        var committed = await _repo.CommittedAsync(request.Id, order.Id, ct);     // everything except this order
        var lines = await BuildLinesAsync(order.OrganizationId, request, dto.Lines, null, committed, ct);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(order, dto.RowVersion);

        var now = DateTime.UtcNow;
        order.ExpectedDeliveryDate = dto.ExpectedDeliveryDate;
        order.PaymentTermsDays = dto.PaymentTermsDays;
        order.Notes = Clean(dto.Notes);
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;
        request.UpdatedAt = now;
        request.UpdatedBy = _user.UserId;

        // Change the lines in place (keeps their ids): update the ones that stay, remove the others, add the new ones.
        var wanted = lines.ToDictionary(l => l.PurchaseRequestLineId);
        foreach (var existing in order.Lines.ToList())
        {
            if (wanted.TryGetValue(existing.PurchaseRequestLineId, out var w))
            {
                existing.OrderedQuantity = w.OrderedQuantity;
                existing.UnitPrice = w.UnitPrice;
                existing.TaxPercent = w.TaxPercent;
                existing.LineAmount = w.LineAmount;
                existing.TaxAmount = w.TaxAmount;
                existing.LineTotal = w.LineTotal;
                wanted.Remove(existing.PurchaseRequestLineId);
            }
            else
            {
                _repo.RemoveLine(existing);
            }
        }
        foreach (var w in wanted.Values) order.Lines.Add(w);

        _audit.Record("PurchaseOrderUpdated", "PurchaseOrder", id, null, new { order.PoNumber, Lines = lines.Count });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- the order cycle ----------

    public async Task<PurchaseOrderDto> ApproveAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only an approver can approve an order.");

        var order = await LoadAsync(id, withLines: false, ct);
        if (order.Status != PurchaseOrderStatus.Draft)
            throw new BusinessRuleException($"Only a draft order can be approved. This one is {order.Status}.");
        await EnsureProjectOpenAsync(order.ProjectId, ct);

        var supplier = await _suppliers.GetEntityAsync(order.SupplierId, order.OrganizationId, ct);
        if (supplier is null || !supplier.IsActive)
            throw new BusinessRuleException("The supplier of this order is switched off.");

        var now = DateTime.UtcNow;
        order.Status = PurchaseOrderStatus.Approved;
        order.ApprovedBy = _user.UserId;
        order.ApprovedAt = now;
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseOrderApproved", "PurchaseOrder", id, null, new { order.PoNumber });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // "No more deliveries are coming": what never arrived is freed so it can be ordered elsewhere.
    public async Task<PurchaseOrderDto> CloseAsync(long id, ClosePurchaseOrderDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only an approver can close an order.");

        var order = await LoadAsync(id, withLines: false, ct);
        var receipts = await _repo.PostedReceiptCountAsync(id, ct);

        var allowed = order.Status == PurchaseOrderStatus.PartiallyReceived
                      || (order.Status == PurchaseOrderStatus.Approved && receipts > 0);
        if (!allowed)
        {
            if (order.Status == PurchaseOrderStatus.Approved)
                throw new BusinessRuleException("Nothing has been delivered on this order. Cancel it instead of closing it.");
            throw new BusinessRuleException($"A {order.Status} order cannot be closed short.");
        }

        var now = DateTime.UtcNow;
        order.Status = PurchaseOrderStatus.Closed;
        order.ClosedBy = _user.UserId;
        order.ClosedAt = now;
        order.ClosureNote = dto.Reason.Trim();
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        _audit.Record("PurchaseOrderClosed", "PurchaseOrder", id, null, new { order.PoNumber, Reason = order.ClosureNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<PurchaseOrderDto> CancelAsync(long id, CancelPurchaseOrderDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Approve) throw new ForbiddenException("Only an approver can cancel an order.");

        var order = await LoadAsync(id, withLines: false, ct);
        if (order.Status is not (PurchaseOrderStatus.Draft or PurchaseOrderStatus.Approved))
            throw new BusinessRuleException($"A {order.Status} order cannot be cancelled.");
        if (await _repo.PostedReceiptCountAsync(id, ct) > 0)
            throw new BusinessRuleException("This order has goods receipts. Cancel them first, or close the order short.");

        var now = DateTime.UtcNow;
        order.Status = PurchaseOrderStatus.Cancelled;
        order.ClosedBy = _user.UserId;
        order.ClosedAt = now;
        order.ClosureNote = dto.Reason.Trim();
        order.UpdatedAt = now;
        order.UpdatedBy = _user.UserId;

        await SyncRequestStatusAsync(order, ct);

        _audit.Record("PurchaseOrderCancelled", "PurchaseOrder", id, null, new { order.PoNumber, Reason = order.ClosureNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Manage) throw new ForbiddenException();

        var order = await LoadAsync(id, withLines: true, ct);
        if (order.Status != PurchaseOrderStatus.Draft)
            throw new BusinessRuleException("Only a draft order can be discarded. Cancel an approved order instead.");

        await SyncRequestStatusAsync(order, ct);

        _audit.Record("PurchaseOrderDiscarded", "PurchaseOrder", id, new { order.PoNumber, Lines = order.Lines.Count }, null);
        _repo.Remove(order);                              // a draft has no history yet, so it is safe to remove
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    private async Task<PurchaseOrder> LoadAsync(long id, bool withLines, CancellationToken ct) =>
        await _repo.GetEntityAsync(id, _access.Scope(), withLines, ct) ?? throw new NotFoundException("Purchase order not found.");

    private async Task EnsureProjectOpenAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its orders cannot be changed.");
    }

    // A request with no live order goes back to "approved". One with a live order stays "ordered".
    private async Task SyncRequestStatusAsync(PurchaseOrder order, CancellationToken ct)
    {
        var request = await _procurement.GetRequestEntityAsync(order.PurchaseRequestId, _access.Scope(), withLines: false, ct);
        if (request is null) return;

        var active = await _repo.ActiveOrderCountAsync(request.Id, order.Id, ct);
        var next = active > 0 ? PurchaseRequestStatus.Ordered : PurchaseRequestStatus.Approved;
        if ((request.Status == PurchaseRequestStatus.Ordered || request.Status == PurchaseRequestStatus.Approved) && request.Status != next)
            request.Status = next;

        request.UpdatedAt = DateTime.UtcNow;
        request.UpdatedBy = _user.UserId;
    }

    // Every line must be a line of THIS request, fit its unit, and stay within what is left to order.
    // Prices come from the quotation when there is one, otherwise from the typed values.
    private async Task<List<PurchaseOrderLine>> BuildLinesAsync(long orgId, PurchaseRequest request,
        IReadOnlyList<PurchaseOrderLineInput> input, Quotation? quotation, Dictionary<long, decimal> committed, CancellationToken ct)
    {
        var requestLines = request.Lines.ToDictionary(l => l.Id);
        foreach (var i in input)
            if (!requestLines.ContainsKey(i.PurchaseRequestLineId))
                throw new BusinessRuleException("One of the lines does not belong to this purchase request.");

        var materials = await _procurement.GetMaterialsAsync(orgId,
            input.Select(i => requestLines[i.PurchaseRequestLineId].MaterialId).Distinct().ToList(), ct);
        var quoted = quotation?.Lines.ToDictionary(l => l.PurchaseRequestLineId);

        var result = new List<PurchaseOrderLine>();
        foreach (var i in input)
        {
            var rl = requestLines[i.PurchaseRequestLineId];
            if (!materials.TryGetValue(rl.MaterialId, out var m)) throw new BusinessRuleException("One of the materials does not exist.");
            if (!m.IsActive) throw new BusinessRuleException($"{m.Name} is switched off.");
            if (!InventoryRules.ScaleOk(i.Quantity, m.UnitDecimals))
                throw new BusinessRuleException($"{m.Name} is counted in {m.UnitCode}, which allows {m.UnitDecimals} decimal place(s).");

            var already = committed.GetValueOrDefault(rl.Id);
            var left = rl.Quantity - already;
            if (i.Quantity > left)
                throw new BusinessRuleException(
                    $"{m.Name}: only {Math.Max(0m, left):0.###} {m.UnitCode} are left to order (requested {rl.Quantity:0.###}, already on other orders {already:0.###}).");

            decimal price, tax;
            if (quoted is not null)
            {
                if (!quoted.TryGetValue(rl.Id, out var ql))
                    throw new BusinessRuleException($"That quotation does not include {m.Name}.");
                price = ql.UnitPrice;
                tax = ql.TaxPercent;
            }
            else
            {
                price = i.UnitPrice ?? throw new BusinessRuleException($"Enter the price of {m.Name}.");
                tax = i.TaxPercent ?? throw new BusinessRuleException($"Enter the GST of {m.Name}.");
            }

            var (amount, taxAmount, total) = PurchasingRules.LineAmounts(i.Quantity, price, tax);
            result.Add(new PurchaseOrderLine
            {
                OrganizationId = orgId,
                PurchaseRequestLineId = rl.Id,
                MaterialId = rl.MaterialId,
                UnitId = rl.UnitId,
                OrderedQuantity = i.Quantity,
                UnitPrice = price,
                TaxPercent = tax,
                LineAmount = amount,
                TaxAmount = taxAmount,
                LineTotal = total
            });
        }
        return result;
    }
}