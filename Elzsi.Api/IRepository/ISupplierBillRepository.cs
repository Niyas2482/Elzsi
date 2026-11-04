using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface ISupplierBillRepository
{
    // ---- bills (all reads are scoped to the user's projects) ----
    Task<PagedResult<SupplierBillDto>> SearchBillsAsync(DataScope scope, SupplierBillListQuery q, CancellationToken ct);
    Task<SupplierBillDto?> GetBillDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<SupplierBill?> GetBillEntityAsync(long id, DataScope scope, bool withLines, CancellationToken ct);
    Task<bool> InvoiceExistsAsync(long orgId, long supplierId, string invoiceNumber, long? excludeBillId, CancellationToken ct);
    // How much of each order line is on bills that are not cancelled (drafts count, so nobody can bill the same goods twice).
    Task<Dictionary<long, decimal>> BilledQuantitiesAsync(IReadOnlyCollection<long> orderLineIds, long? excludeBillId, CancellationToken ct);
    Task<List<PayableRowDto>> PayablesAsync(DataScope scope, CancellationToken ct);

    // ---- payments ----
    Task<List<SupplierPaymentDto>> PaymentsOfBillAsync(long billId, CancellationToken ct);
    Task<PagedResult<SupplierPaymentDto>> SearchPaymentsAsync(DataScope scope, SupplierPaymentListQuery q, CancellationToken ct);
    Task<SupplierPaymentDto?> GetPaymentDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<SupplierPayment?> GetPaymentEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<long?> FindPaymentByKeyAsync(long orgId, long userId, Guid key, CancellationToken ct);

    // ---- writes ----
    void AddBill(SupplierBill bill);
    void RemoveBill(SupplierBill bill);
    void RemoveBillLine(SupplierBillLine line);
    void AddPayment(SupplierPayment payment);
    void SetOriginalRowVersion(SupplierBill bill, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}