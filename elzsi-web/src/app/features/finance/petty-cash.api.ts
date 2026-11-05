import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  AddExpenseBody, AddFundingBody, CreateAccountBody, DecideReplenishmentBody,
  PettyCashAccountDto, PettyCashLedgerDto, PettyCashTransactionDto,
  RequestReplenishmentBody, UpdateAccountBody,
} from './petty-cash.models';

type Q = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class PettyCashApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  accounts(q: Q) { return this.http.get<PagedResult<PettyCashAccountDto>>(`${this.root}/petty-cash/accounts`, { params: toParams(q) }); }
  ledger(id: number) { return this.http.get<PettyCashLedgerDto>(`${this.root}/petty-cash/accounts/${id}`); }
  createAccount(body: CreateAccountBody) { return this.http.post<PettyCashAccountDto>(`${this.root}/petty-cash/accounts`, body); }
  updateAccount(id: number, body: UpdateAccountBody) { return this.http.put<PettyCashAccountDto>(`${this.root}/petty-cash/accounts/${id}`, body); }
  fund(id: number, body: AddFundingBody) { return this.http.post<PettyCashTransactionDto>(`${this.root}/petty-cash/accounts/${id}/fund`, body); }
  expense(id: number, body: AddExpenseBody) { return this.http.post<PettyCashTransactionDto>(`${this.root}/petty-cash/accounts/${id}/expense`, body); }
  replenish(id: number, body: RequestReplenishmentBody) { return this.http.post<PettyCashTransactionDto>(`${this.root}/petty-cash/accounts/${id}/replenish`, body); }
  decide(txId: number, body: DecideReplenishmentBody) { return this.http.post<PettyCashTransactionDto>(`${this.root}/petty-cash/transactions/${txId}/decide`, body); }
}