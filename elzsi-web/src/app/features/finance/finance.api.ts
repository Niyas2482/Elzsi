import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  ApprovalLimitDto, BudgetRevisionDto, BudgetSummaryDto, CreateExpenseBody, ExpenseCategoryDto, ExpenseDto,
  MyApprovalDto, SetBudgetBody, UpdateExpenseBody, UserLite,
} from './finance.models';

type Q = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class FinanceApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  // ---------- categories ----------
  categories(includeInactive = false) { return this.http.get<ExpenseCategoryDto[]>(`${this.root}/expense-categories`, { params: toParams({ includeInactive }) }); }
  createCategory(name: string) { return this.http.post<ExpenseCategoryDto>(`${this.root}/expense-categories`, { name }); }
  renameCategory(id: number, name: string) { return this.http.put<ExpenseCategoryDto>(`${this.root}/expense-categories/${id}`, { name }); }
  deactivateCategory(id: number) { return this.http.post<void>(`${this.root}/expense-categories/${id}/deactivate`, {}); }
  activateCategory(id: number) { return this.http.post<void>(`${this.root}/expense-categories/${id}/activate`, {}); }

  // ---------- approval limits ----------
  limits() { return this.http.get<ApprovalLimitDto[]>(`${this.root}/approval-limits`); }
  myApproval() { return this.http.get<MyApprovalDto>(`${this.root}/approval-limits/me`); }
  setLimit(userId: number, limit: number) { return this.http.put<ApprovalLimitDto>(`${this.root}/approval-limits/${userId}`, { limit }); }
  removeLimit(userId: number) { return this.http.delete<void>(`${this.root}/approval-limits/${userId}`); }
  users() { return this.http.get<PagedResult<UserLite>>(`${this.root}/users`, { params: toParams({ pageSize: 100, isActive: true }) }); }

  // ---------- budgets ----------
  budget(projectId: number) { return this.http.get<BudgetSummaryDto>(`${this.root}/projects/${projectId}/budget`); }
  revisions(projectId: number) { return this.http.get<BudgetRevisionDto[]>(`${this.root}/projects/${projectId}/budget/revisions`); }
  setBudget(projectId: number, categoryId: number, body: SetBudgetBody) {
    return this.http.put<BudgetSummaryDto>(`${this.root}/projects/${projectId}/budget/${categoryId}`, body);
  }

  // ---------- expenses ----------
  expenses(q: Q) { return this.http.get<PagedResult<ExpenseDto>>(`${this.root}/expenses`, { params: toParams(q) }); }
  expense(id: number) { return this.http.get<ExpenseDto>(`${this.root}/expenses/${id}`); }
  createExpense(body: CreateExpenseBody) { return this.http.post<ExpenseDto>(`${this.root}/expenses`, body); }
  updateExpense(id: number, body: UpdateExpenseBody) { return this.http.put<ExpenseDto>(`${this.root}/expenses/${id}`, body); }
  submitExpense(id: number) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/submit`, {}); }
  approveExpense(id: number, note: string | null, overrideBudget: boolean) {
    return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/approve`, { note, overrideBudget });
  }
  rejectExpense(id: number, note: string) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/reject`, { note }); }
  reopenExpense(id: number) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/reopen`, {}); }
  cancelExpense(id: number, reason: string) { return this.http.post<ExpenseDto>(`${this.root}/expenses/${id}/cancel`, { reason }); }
  discardExpense(id: number) { return this.http.delete<void>(`${this.root}/expenses/${id}`); }
}