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

// A payment and the bill's running total are saved in ONE save, so the two can never disagree.
public class SupplierPaymentService : ISupplierPaymentService
{
    private readonly ISupplierBillRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public SupplierPaymentService(ISupplierBillRepository repo, ICurrentUser user, IProjectAccessService access,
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

    private async Task RequirePayAsync(CancellationToken ct)
    {
        if (!await _perms.HasAsync(Permissions.FinancePay, ct)) throw new ForbiddenException();
    }

    private static SupplierPaymentDto Decorate(SupplierPaymentDto p)
    {
        p.CanCancel = p.Status == SupplierPaymentStatus.Posted;
        return p;
    }

    // ---------- read ----------

    public async Task<PagedResult<SupplierPaymentDto>> ListAsync(SupplierPaymentListQuery q, CancellationToken ct)
    {
        await RequirePayAsync(ct);
        var page = await _repo.SearchPaymentsAsync(_access.Scope(), q, ct);
        foreach (var p in page.Items) Decorate(p);
        return page;
    }

    public async Task<SupplierPaymentDto> GetAsync(long id, CancellationToken ct)
    {
        await RequirePayAsync(ct);
        var dto = await _repo.GetPaymentDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Payment not found.");
        return Decorate(dto);
    }

    // ---------- pay a bill ----------

    public async Task<SupplierPaymentResult> CreateAsync(long billId, CreateSupplierPaymentDto dto, CancellationToken ct)
    {
        await RequirePayAsync(ct);
        var orgId = _user.OrganizationId;

        // The same request key again: return what was posted the first time, post nothing new.
        if (dto.IdempotencyKey.HasValue)
        {
            var existingId = await _repo.FindPaymentByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
            if (existingId.HasValue) return new SupplierPaymentResult(await GetAsync(existingId.Value, ct), false);
        }

        var bill = await _repo.GetBillEntityAsync(billId, _access.Scope(), withLines: false, ct) ?? throw new NotFoundException("Bill not found.");

        if (bill.Status is not (SupplierBillStatus.Posted or SupplierBillStatus.PartiallyPaid))
            throw new BusinessRuleException(bill.Status switch
            {
                SupplierBillStatus.Draft => "This bill is still a draft. Post it before paying it.",
                SupplierBillStatus.Paid => "This bill is already fully paid.",
                _ => $"A {bill.Status} bill cannot be paid."
            });

        if (dto.PaymentDate < bill.BillDate)
            throw new BusinessRuleException($"The payment cannot be dated before the bill ({bill.BillDate:dd MMM yyyy}).");

        var amount = FinanceRules.Round2(dto.Amount);
        var outstanding = bill.GrandTotal - bill.PaidAmount;
        if (amount > outstanding)
            throw new BusinessRuleException($"The payment is more than what is owed. Outstanding on this bill: {Money(outstanding)}.");

        var number = await _numbers.NextAsync(orgId, "PY", ct);   // saved straight away, before the payment is added

        var now = DateTime.UtcNow;
        var payment = new SupplierPayment
        {
            OrganizationId = orgId,
            PaymentNumber = $"PY-{number:D6}",
            SupplierBillId = bill.Id,
            PaymentDate = dto.PaymentDate,
            Amount = amount,
            PaymentMode = dto.Mode,
            ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank(),
            Notes = dto.Notes.ToNullIfBlank(),
            Status = SupplierPaymentStatus.Posted,
            IdempotencyKey = dto.IdempotencyKey,
            CreatedBy = _user.UserId
        };

        // The bill's running total changes in the same save. If another payment was posted a moment ago, this gets 409.
        bill.PaidAmount += amount;
        bill.Status = BillingRules.StatusFromPaid(bill.PaidAmount, bill.GrandTotal);
        bill.UpdatedAt = now;
        bill.UpdatedBy = _user.UserId;

        _repo.AddPayment(payment);
        try
        {
            await _repo.SaveAsync(ct);
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            if (dto.IdempotencyKey.HasValue)
            {
                var existingId = await _repo.FindPaymentByKeyAsync(orgId, _user.UserId, dto.IdempotencyKey.Value, ct);
                if (existingId.HasValue) return new SupplierPaymentResult(await GetAsync(existingId.Value, ct), false);
            }
            throw new ConflictException("Another payment was posted at the same moment. Please try again.");
        }

        _audit.Record("SupplierPaymentPosted", "SupplierPayment", payment.Id, null,
            new { payment.PaymentNumber, bill.BillNumber, Amount = amount, Mode = dto.Mode.ToString(), payment.ReferenceNumber, BillStatus = bill.Status.ToString() });
        await _repo.SaveAsync(ct);

        return new SupplierPaymentResult(await GetAsync(payment.Id, ct), true);
    }

    // ---------- cancel a wrong payment: the bill goes back to what it was ----------

    public async Task<SupplierPaymentDto> CancelAsync(long id, CancelSupplierPaymentDto dto, CancellationToken ct)
    {
        await RequirePayAsync(ct);

        var scope = _access.Scope();
        var payment = await _repo.GetPaymentEntityAsync(id, scope, ct) ?? throw new NotFoundException("Payment not found.");
        if (payment.Status != SupplierPaymentStatus.Posted)
            throw new BusinessRuleException("This payment is already cancelled.");

        var bill = await _repo.GetBillEntityAsync(payment.SupplierBillId, scope, withLines: false, ct) ?? throw new NotFoundException("Bill not found.");
        if (bill.PaidAmount < payment.Amount)
            throw new BusinessRuleException("The bill's paid amount is smaller than this payment, so it cannot be cancelled. Contact support.");

        var now = DateTime.UtcNow;
        payment.Status = SupplierPaymentStatus.Cancelled;
        payment.CancelledBy = _user.UserId;
        payment.CancelledAt = now;
        payment.CancelReason = dto.Reason.Trim();

        bill.PaidAmount -= payment.Amount;
        bill.Status = BillingRules.StatusFromPaid(bill.PaidAmount, bill.GrandTotal);
        bill.UpdatedAt = now;
        bill.UpdatedBy = _user.UserId;

        _audit.Record("SupplierPaymentCancelled", "SupplierPayment", id, new { payment.PaymentNumber, bill.BillNumber, payment.Amount },
            new { Reason = payment.CancelReason, BillStatus = bill.Status.ToString() });
        await _repo.SaveAsync(ct);

        return await GetAsync(id, ct);
    }
}