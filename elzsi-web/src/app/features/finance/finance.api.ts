import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  ApprovalLimitDto, BillableLineDto, BillDto, BillPaymentDto, BudgetRevisionDto, BudgetSummaryDto,
  ClientReceiptDto, ClientReceiptListDto, CreateBillBody, CreateClientReceiptBody, CreateExpenseBody,
  CreateInvoiceBody, CreatePaymentBody, ExpenseCategoryDto, ExpenseDto, InvoiceDto, MyApprovalDto,
  PayablesDto, ReceivablesDto, SetBudgetBody, SupplierPaymentListDto, UpdateBillBody,
  UpdateExpenseBody, UpdateInvoiceBody, UserLite,
} from './finance.models';

type Q = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  // categories
  categories(includeInactive = false) { return this.http.get<ExpenseCategoryDto[]>(`${this.root}/expense-categories`, { params: toParams({ includeInactive }) }); }
  createCategory(name: string) { return this.http.post<ExpenseCategoryDto>(`${this.root}/expense-categories`, { name }); }
  renameCategory(id: number, name: string) { return this.http.put<ExpenseCategoryDto>(`${this.root}/expense-categories/${id}`, { name }); }
  deactivateCategory(id: number) { return this.http.post<void>(`${this.root}/expense-categories/${id}/deactivate`, {}); }
  activateCategory(id: number) { return this.http.post<void>(`${this.root}/expense-categories/${id}/activate`, {}); }

  // approval limits
  limits() { return this.http.get<ApprovalLimitDto[]>(`${this.root}/approval-limits`); }
  myApproval() { return this.http.get<MyApprovalDto>(`${this.root}/approval-limits/me`); }
  setLimit(userId: number, limit: number) { return this.http.put<ApprovalLimitDto>(`${this.root}/approval-limits/${userId}`, { limit }); }
  removeLimit(userId: number) { return this.http.delete<void>(`${this.root}/approval-limits/${userId}`); }
  users() { return this.http.get<PagedResult<UserLite>>(`${this.root}/users`, { params: toParams({ pageSize: 100, isActive: true }) }); }

  // budgets
  budget(projectId: number) { return this.http.get<BudgetSummaryDto>(`${this.root}/projects/${projectId}/budget`); }
  revisions(projectId: number) { return this.http.get<BudgetRevisionDto[]>(`${this.root}/projects/${projectId}/budget/revisions`); }
  setBudget(projectId: number, categoryId: number, body: SetBudgetBody) { return this.http.put<BudgetSummaryDto>(`${this.root}/projects/${projectId}/budget/${categoryId}`, body); }

  // expenses
  expenses(q: Q) { return this.http.get<PagedResult<ExpenseDto>>(`${this.root}/expenses`, { params: toParams(q) }); }
  expense(id: number) { return this.http.get<ExpenseDto>(`${this.root}/expenses/${id}`); }
  createExpense(body: CreateExpenseBody) { return this.http.post<ExpenseDto>(`${this.root}/expenses`, body); }
  updateExpense(id: number, body: UpdateExpenseBody) { return this.http.put<ExpenseDto>(`${this.root}/expenses/${id}`, body); }
  submitExpense(id: number) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/submit`, {}); }
  approveExpense(id: number, note: string | null, overrideBudget: boolean) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/approve`, { note, overrideBudget }); }
  rejectExpense(id: number, note: string) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/reject`, { note }); }
  reopenExpense(id: number) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/reopen`, {}); }
  cancelExpense(id: number, reason: string) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/cancel`, { reason }); }
  discardExpense(id: number) { return this.http.delete<void>(`${this.root}/expenses/${id}`); }

  // supplier bills
  bills(q: Q) { return this.http.get<PagedResult<BillDto>>(`${this.root}/supplier-bills`, { params: toParams(q) }); }
  bill(id: number) { return this.http.get<BillDto>(`${this.root}/supplier-bills/${id}`); }
  payables() { return this.http.get<PayablesDto>(`${this.root}/supplier-bills/payables`); }
  billableLines(orderId: number) { return this.http.get<BillableLineDto[]>(`${this.root}/purchase-orders/${orderId}/billable-lines`); }
  createBill(orderId: number, body: CreateBillBody) { return this.http.post<BillDto>(`${this.root}/purchase-orders/${orderId}/supplier-bills`, body); }
  updateBill(id: number, body: UpdateBillBody) { return this.http.put<BillDto>(`${this.root}/supplier-bills/${id}`, body); }
  postBill(id: number) { return this.http.post<BillDto>(`${this.root}/supplier-bills/${id}/post`, {}); }
  cancelBill(id: number, reason: string) { return this.http.post<BillDto>(`${this.root}/supplier-bills/${id}/cancel`, { reason }); }
  discardBill(id: number) { return this.http.delete<void>(`${this.root}/supplier-bills/${id}`); }

  // supplier payments
  supplierPayments(q: Q) { return this.http.get<PagedResult<SupplierPaymentListDto>>(`${this.root}/supplier-payments`, { params: toParams(q) }); }
  createPayment(billId: number, body: CreatePaymentBody) { return this.http.post<BillPaymentDto>(`${this.root}/supplier-bills/${billId}/payments`, body); }
  cancelPayment(id: number, reason: string) { return this.http.post<BillPaymentDto>(`${this.root}/supplier-payments/${id}/cancel`, { reason }); }

  // client invoices
  invoices(q: Q) { return this.http.get<PagedResult<InvoiceDto>>(`${this.root}/client-invoices`, { params: toParams(q) }); }
  invoice(id: number) { return this.http.get<InvoiceDto>(`${this.root}/client-invoices/${id}`); }
  receivables() { return this.http.get<ReceivablesDto>(`${this.root}/client-invoices/receivables`); }
  createInvoice(body: CreateInvoiceBody) { return this.http.post<InvoiceDto>(`${this.root}/client-invoices`, body); }
  updateInvoice(id: number, body: UpdateInvoiceBody) { return this.http.put<InvoiceDto>(`${this.root}/client-invoices/${id}`, body); }
  postInvoice(id: number) { return this.http.post<InvoiceDto>(`${this.root}/client-invoices/${id}/post`, {}); }
  cancelInvoice(id: number, reason: string) { return this.http.post<InvoiceDto>(`${this.root}/client-invoices/${id}/cancel`, { reason }); }
  discardInvoice(id: number) { return this.http.delete<void>(`${this.root}/client-invoices/${id}`); }

  // client receipts
  clientReceipts(q: Q) { return this.http.get<PagedResult<ClientReceiptListDto>>(`${this.root}/client-receipts`, { params: toParams(q) }); }
  createClientReceipt(invoiceId: number, body: CreateClientReceiptBody) { return this.http.post<ClientReceiptDto>(`${this.root}/client-invoices/${invoiceId}/receipts`, body); }
  cancelClientReceipt(id: number, reason: string) { return this.http.post<ClientReceiptDto>(`${this.root}/client-receipts/${id}/cancel`, { reason }); }
}