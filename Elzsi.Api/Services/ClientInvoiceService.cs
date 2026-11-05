using System.Globalization;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class ClientInvoiceService : IClientInvoiceService
{
    private readonly IClientInvoiceRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    // The total invoiced can go up to this multiple of the approved budget before being refused.
    private const decimal OverrunLimit = 1.5m;

    public ClientInvoiceService(IClientInvoiceRepository repo, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private static string Money(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    private async Task RequireManageAsync(CancellationToken ct)
    {
        if (!await _perms.HasAsync(Permissions.FinanceManage, ct)) throw new ForbiddenException();
    }

    private static void Decorate(ClientInvoiceDto d, bool manage)
    {
        var live = d.Status is ClientInvoiceStatus.Posted or ClientInvoiceStatus.PartiallyReceived;
        d.Outstanding = live ? d.TotalAmount - d.ReceivedAmount : 0m;
        d.IsOverdue = d.Outstanding > 0 && d.DueDate < IndiaTime.Today;

        d.CanEdit = manage && d.Status == ClientInvoiceStatus.Draft;
        d.CanPost = d.CanEdit;
        d.CanDiscard = manage && d.Status == ClientInvoiceStatus.Draft;
        d.CanCancel = manage && d.Status == ClientInvoiceStatus.Posted && d.ReceivedAmount == 0;
        d.CanReceive = manage && live;
    }

    // ---------- reads ----------

    public async Task<PagedResult<ClientInvoiceDto>> ListAsync(ClientInvoiceListQuery q, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);

        var page = await _repo.SearchAsync(_access.Scope(), q, ct);
        foreach (var inv in page.Items) Decorate(inv, true);
        return page;
    }

    public async Task<ClientInvoiceDto> GetAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Invoice not found.");
        Decorate(dto, true);
        foreach (var r in dto.Receipts) r.CanCancel = r.Status == ClientReceiptStatus.Posted;
        return dto;
    }

    public async Task<ReceivablesDto> ReceivablesAsync(CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var rows = await _repo.ReceivablesAsync(_access.Scope(), ct);
        return new ReceivablesDto
        {
            Clients = rows,
            TotalOutstanding = rows.Sum(r => r.Outstanding),
            TotalOverdue = rows.Sum(r => r.Overdue),
            OpenInvoices = rows.Sum(r => r.OpenInvoices)
        };
    }

    public async Task<ProjectInvoicingSummaryDto> ProjectSummaryAsync(long projectId, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        // Throws 404 if not in scope
        await _access.GetProjectAsync(projectId, track: false, ct);

        // Extra guard: must be in this user's project list
        var scope = _access.Scope();
        if (!scope.ProjectIds.Contains(projectId))
            throw new NotFoundException("Project not found.");

        return await _repo.ProjectSummaryAsync(projectId, ct);
    }

    // ---------- create / edit ----------

    public async Task<ClientInvoiceDto> CreateAsync(CreateClientInvoiceDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        // This throws 404 if the project is not in the caller's scope
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);
        var orgId = _user.OrganizationId;

        // Extra guard: the project must be in this user's accessible project list
        var scope = _access.Scope();
        if (!scope.ProjectIds.Contains(project.Id))
            throw new NotFoundException("Project not found.");

        await CheckBudgetAsync(project, dto.Amount, dto.TaxPercent, null, ct);

        var number = await _numbers.NextAsync(orgId, "CI", ct);
        var (tax, total) = Amounts(dto.Amount, dto.TaxPercent);

        var invoice = new ClientInvoice
        {
            OrganizationId = orgId,
            InvoiceNumber = $"CI-{number:D6}",
            ClientReferenceNumber = dto.ClientReferenceNumber.ToNullIfBlank(),
            ProjectId = project.Id,
            ClientId = project.ClientId,
            InvoiceDate = dto.InvoiceDate,
            DueDate = dto.DueDate ?? dto.InvoiceDate.AddDays(30),
            Description = dto.Description.Trim(),
            Notes = dto.Notes.ToNullIfBlank(),
            Amount = FinanceRules.Round2(dto.Amount),
            TaxPercent = dto.TaxPercent,
            TaxAmount = tax,
            TotalAmount = total,
            Status = ClientInvoiceStatus.Draft,
            CreatedBy = _user.UserId
        };

        _repo.Add(invoice);
        await _repo.SaveAsync(ct);

        _audit.Record("ClientInvoiceCreated", "ClientInvoice", invoice.Id, null,
            new { invoice.InvoiceNumber, Project = project.ProjectCode, invoice.TotalAmount, invoice.DueDate });
        await _repo.SaveAsync(ct);
        return await GetAsync(invoice.Id, ct);
    }
    public async Task<ClientInvoiceDto> UpdateAsync(long id, UpdateClientInvoiceDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var invoice = await LoadAsync(id, ct);
        if (invoice.Status != ClientInvoiceStatus.Draft)
            throw new BusinessRuleException($"Only a draft invoice can be edited. This one is {invoice.Status}.");

        var project = await _access.GetProjectAsync(invoice.ProjectId, track: false, ct);
        await CheckBudgetAsync(project, dto.Amount, dto.TaxPercent, id, ct);

        _repo.SetOriginalRowVersion(invoice, dto.RowVersion);

        var (tax, total) = Amounts(dto.Amount, dto.TaxPercent);
        invoice.ClientReferenceNumber = dto.ClientReferenceNumber.ToNullIfBlank();
        invoice.InvoiceDate = dto.InvoiceDate;
        invoice.DueDate = dto.DueDate ?? dto.InvoiceDate.AddDays(30);
        invoice.Description = dto.Description.Trim();
        invoice.Notes = dto.Notes.ToNullIfBlank();
        invoice.Amount = FinanceRules.Round2(dto.Amount);
        invoice.TaxPercent = dto.TaxPercent;
        invoice.TaxAmount = tax;
        invoice.TotalAmount = total;
        invoice.UpdatedAt = DateTime.UtcNow;
        invoice.UpdatedBy = _user.UserId;

        _audit.Record("ClientInvoiceUpdated", "ClientInvoice", id, null, new { invoice.InvoiceNumber, invoice.TotalAmount });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- post, cancel, discard ----------

    public async Task<ClientInvoiceDto> PostAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var invoice = await LoadAsync(id, ct);
        if (invoice.Status != ClientInvoiceStatus.Draft)
            throw new BusinessRuleException($"Only a draft invoice can be posted. This one is {invoice.Status}.");

        var now = DateTime.UtcNow;
        invoice.Status = ClientInvoiceStatus.Posted;
        invoice.PostedAt = now;
        invoice.PostedBy = _user.UserId;
        invoice.UpdatedAt = now;
        invoice.UpdatedBy = _user.UserId;

        _audit.Record("ClientInvoicePosted", "ClientInvoice", id, null,
            new { invoice.InvoiceNumber, invoice.TotalAmount, invoice.DueDate });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ClientInvoiceDto> CancelAsync(long id, CancelClientInvoiceDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var invoice = await LoadAsync(id, ct);

        if (invoice.Status == ClientInvoiceStatus.Draft)
            throw new BusinessRuleException("A draft invoice is discarded, not cancelled.");
        if (invoice.ReceivedAmount > 0)
            throw new BusinessRuleException("This invoice has receipts. Cancel the receipts first.");
        if (invoice.Status == ClientInvoiceStatus.Cancelled)
            throw new BusinessRuleException("This invoice is already cancelled.");

        var now = DateTime.UtcNow;
        invoice.Status = ClientInvoiceStatus.Cancelled;
        invoice.CancelledBy = _user.UserId;
        invoice.CancelledAt = now;
        invoice.CancelReason = dto.Reason.Trim();
        invoice.UpdatedAt = now;
        invoice.UpdatedBy = _user.UserId;

        _audit.Record("ClientInvoiceCancelled", "ClientInvoice", id, null,
            new { invoice.InvoiceNumber, Reason = invoice.CancelReason });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var invoice = await LoadAsync(id, ct);
        if (invoice.Status != ClientInvoiceStatus.Draft)
            throw new BusinessRuleException("Only a draft invoice can be discarded. A posted invoice is cancelled instead.");

        _audit.Record("ClientInvoiceDiscarded", "ClientInvoice", id,
            new { invoice.InvoiceNumber, invoice.TotalAmount }, null);
        _repo.Remove(invoice);
        await _repo.SaveAsync(ct);
    }

    // ---------- receipts ----------

    public async Task<PagedResult<ClientReceiptDto>> ListReceiptsAsync(ClientReceiptListQuery q, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        return await _repo.SearchReceiptsAsync(_access.Scope(), q, ct);
    }

    public async Task<ClientReceiptResult> ReceiveAsync(long invoiceId, CreateClientReceiptDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var orgId = _user.OrganizationId;

        if (dto.IdempotencyKey.HasValue)
        {
            var existingId = await _repo.FindByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
            if (existingId.HasValue)
            {
                var existing = await _repo.GetReceiptDtoAsync(existingId.Value, _access.Scope(), ct);
                if (existing is not null) return new ClientReceiptResult(existing, false);
            }
        }

        var invoice = await _repo.GetEntityAsync(invoiceId, _access.Scope(), ct)
                      ?? throw new NotFoundException("Invoice not found.");

        if (invoice.Status is not (ClientInvoiceStatus.Posted or ClientInvoiceStatus.PartiallyReceived))
            throw new BusinessRuleException(invoice.Status switch
            {
                ClientInvoiceStatus.Draft => "This invoice is a draft. Post it before recording a receipt.",
                ClientInvoiceStatus.Received => "This invoice is fully received.",
                _ => $"A {invoice.Status} invoice cannot receive payments."
            });

        if (dto.ReceiptDate < invoice.InvoiceDate)
            throw new BusinessRuleException($"The receipt cannot be dated before the invoice ({invoice.InvoiceDate:dd MMM yyyy}).");

        var amount = FinanceRules.Round2(dto.Amount);
        var outstanding = invoice.TotalAmount - invoice.ReceivedAmount;
        if (amount > outstanding)
            throw new BusinessRuleException($"The amount is more than what is still owed. Outstanding: {Money(outstanding)}.");

        var number = await _numbers.NextAsync(orgId, "CR", ct);

        var now = DateTime.UtcNow;
        var receipt = new ClientReceipt
        {
            OrganizationId = orgId,
            ReceiptNumber = $"CR-{number:D6}",
            ClientInvoiceId = invoice.Id,
            ReceiptDate = dto.ReceiptDate,
            Amount = amount,
            PaymentMode = dto.PaymentMode,
            ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank(),
            Notes = dto.Notes.ToNullIfBlank(),
            Status = ClientReceiptStatus.Posted,
            IdempotencyKey = dto.IdempotencyKey,
            CreatedBy = _user.UserId
        };

        invoice.ReceivedAmount += amount;
        invoice.Status = invoice.ReceivedAmount >= invoice.TotalAmount
            ? ClientInvoiceStatus.Received
            : ClientInvoiceStatus.PartiallyReceived;
        invoice.UpdatedAt = now;
        invoice.UpdatedBy = _user.UserId;

        _repo.AddReceipt(receipt);
        try
        {
            await _repo.SaveAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            if (dto.IdempotencyKey.HasValue)
            {
                var existingId = await _repo.FindByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
                if (existingId.HasValue)
                {
                    var existing = await _repo.GetReceiptDtoAsync(existingId.Value, _access.Scope(), ct);
                    if (existing is not null) return new ClientReceiptResult(existing, false);
                }
            }
            throw new ConflictException("Another receipt was posted at the same moment. Please try again.");
        }

        _audit.Record("ClientReceiptPosted", "ClientReceipt", receipt.Id, null,
            new { receipt.ReceiptNumber, invoice.InvoiceNumber, Amount = amount, InvoiceStatus = invoice.Status.ToString() });
        await _repo.SaveAsync(ct);

        var dto2 = await _repo.GetReceiptDtoAsync(receipt.Id, _access.Scope(), ct) ?? throw new NotFoundException("Receipt not found.");
        dto2.CanCancel = true;
        return new ClientReceiptResult(dto2, true);
    }

    public async Task<ClientReceiptDto> CancelReceiptAsync(long id, CancelClientReceiptDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);

        var scope = _access.Scope();
        var receipt = await _repo.GetReceiptEntityAsync(id, scope, ct) ?? throw new NotFoundException("Receipt not found.");
        if (receipt.Status != ClientReceiptStatus.Posted)
            throw new BusinessRuleException("This receipt is already cancelled.");

        var invoice = await _repo.GetEntityAsync(receipt.ClientInvoiceId, scope, ct) ?? throw new NotFoundException("Invoice not found.");
        if (invoice.Status == ClientInvoiceStatus.Cancelled)
            throw new BusinessRuleException("The invoice is cancelled, so its receipts can no longer be changed.");

        var now = DateTime.UtcNow;
        receipt.Status = ClientReceiptStatus.Cancelled;
        receipt.CancelledBy = _user.UserId;
        receipt.CancelledAt = now;
        receipt.CancelReason = dto.Reason.Trim();

        invoice.ReceivedAmount -= receipt.Amount;
        invoice.Status = invoice.ReceivedAmount <= 0
            ? ClientInvoiceStatus.Posted
            : invoice.ReceivedAmount >= invoice.TotalAmount
                ? ClientInvoiceStatus.Received
                : ClientInvoiceStatus.PartiallyReceived;
        invoice.UpdatedAt = now;
        invoice.UpdatedBy = _user.UserId;

        _audit.Record("ClientReceiptCancelled", "ClientReceipt", id,
            new { receipt.ReceiptNumber, invoice.InvoiceNumber, receipt.Amount },
            new { Reason = receipt.CancelReason, InvoiceStatus = invoice.Status.ToString() });
        await _repo.SaveAsync(ct);

        var result = await _repo.GetReceiptDtoAsync(id, scope, ct) ?? throw new NotFoundException("Receipt not found.");
        return result;
    }

    // ---------- private helpers ----------

    private async Task<ClientInvoice> LoadAsync(long id, CancellationToken ct) =>
        await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Invoice not found.");

    private async Task CheckBudgetAsync(Project project, decimal amount, decimal taxPercent, long? excludeId, CancellationToken ct)
    {
        var (_, total) = Amounts(amount, taxPercent);
        var already = await _repo.InvoicedTotalAsync(project.Id, excludeId, ct);
        var limit = project.ApprovedBudget * OverrunLimit;

        if (project.ApprovedBudget > 0 && already + total > limit)
            throw new BusinessRuleException(
                $"The total invoiced ({Money(already + total)}) would exceed {OverrunLimit:P0} of the approved budget " +
                $"({Money(project.ApprovedBudget)}). The limit is {Money(limit)}. " +
                "Raise the project budget or check if an invoice was entered twice.");
    }

    private static (decimal Tax, decimal Total) Amounts(decimal amount, decimal taxPercent)
    {
        var rounded = FinanceRules.Round2(amount);
        var tax = FinanceRules.Round2(rounded * taxPercent / 100m);
        return (tax, rounded + tax);
    }
}