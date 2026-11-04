import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  Comparison, CreateOrderBody, CreateQuotationBody, CreateReceiptBody, CreateRequestBody, OrderDto, OrderingLineDto,
  QuotationDto, ReceiptDto, RequestDto, SaveSupplierBody, SupplierDto, UpdateOrderBody, UpdateQuotationBody, UpdateRequestBody,
} from './purchasing.models';

type Q = Record<string, string | number | boolean | null | undefined>;

@Injectable({ providedIn: 'root' })
export class PurchasingApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  // ---------- suppliers ----------
  suppliers(q: Q) { return this.http.get<PagedResult<SupplierDto>>(`${this.root}/suppliers`, { params: toParams(q) }); }
  supplier(id: number) { return this.http.get<SupplierDto>(`${this.root}/suppliers/${id}`); }
  createSupplier(body: SaveSupplierBody) { return this.http.post<SupplierDto>(`${this.root}/suppliers`, body); }
  updateSupplier(id: number, body: SaveSupplierBody) { return this.http.put<SupplierDto>(`${this.root}/suppliers/${id}`, body); }
  deactivateSupplier(id: number) { return this.http.post<void>(`${this.root}/suppliers/${id}/deactivate`, {}); }
  activateSupplier(id: number) { return this.http.post<void>(`${this.root}/suppliers/${id}/activate`, {}); }

  // ---------- purchase requests ----------
  requests(q: Q) { return this.http.get<PagedResult<RequestDto>>(`${this.root}/purchase-requests`, { params: toParams(q) }); }
  request(id: number) { return this.http.get<RequestDto>(`${this.root}/purchase-requests/${id}`); }
  createRequest(body: CreateRequestBody) { return this.http.post<RequestDto>(`${this.root}/purchase-requests`, body); }
  updateRequest(id: number, body: UpdateRequestBody) { return this.http.put<RequestDto>(`${this.root}/purchase-requests/${id}`, body); }
  submitRequest(id: number) { return this.http.post<RequestDto>(`${this.root}/purchase-requests/${id}/submit`, {}); }
  approveRequest(id: number, note: string | null) { return this.http.post<RequestDto>(`${this.root}/purchase-requests/${id}/approve`, { note }); }
  rejectRequest(id: number, note: string) { return this.http.post<RequestDto>(`${this.root}/purchase-requests/${id}/reject`, { note }); }
  reopenRequest(id: number) { return this.http.post<RequestDto>(`${this.root}/purchase-requests/${id}/reopen`, {}); }
  cancelRequest(id: number, reason: string) { return this.http.post<RequestDto>(`${this.root}/purchase-requests/${id}/cancel`, { reason }); }
  discardRequest(id: number) { return this.http.delete<void>(`${this.root}/purchase-requests/${id}`); }

  // ---------- quotations ----------
  quotations(requestId: number) { return this.http.get<QuotationDto[]>(`${this.root}/purchase-requests/${requestId}/quotations`); }
  comparison(requestId: number) { return this.http.get<Comparison>(`${this.root}/purchase-requests/${requestId}/comparison`); }
  quotation(id: number) { return this.http.get<QuotationDto>(`${this.root}/quotations/${id}`); }
  createQuotation(requestId: number, body: CreateQuotationBody) { return this.http.post<QuotationDto>(`${this.root}/purchase-requests/${requestId}/quotations`, body); }
  updateQuotation(id: number, body: UpdateQuotationBody) { return this.http.put<QuotationDto>(`${this.root}/quotations/${id}`, body); }
  selectQuotation(id: number) { return this.http.post<QuotationDto>(`${this.root}/quotations/${id}/select`, {}); }
  unselectQuotation(id: number) { return this.http.post<QuotationDto>(`${this.root}/quotations/${id}/unselect`, {}); }
  deleteQuotation(id: number) { return this.http.delete<void>(`${this.root}/quotations/${id}`); }

  // ---------- purchase orders ----------
  orders(q: Q) { return this.http.get<PagedResult<OrderDto>>(`${this.root}/purchase-orders`, { params: toParams(q) }); }
  order(id: number) { return this.http.get<OrderDto>(`${this.root}/purchase-orders/${id}`); }
  remaining(requestId: number) { return this.http.get<OrderingLineDto[]>(`${this.root}/purchase-requests/${requestId}/remaining`); }
  createOrder(requestId: number, body: CreateOrderBody) { return this.http.post<OrderDto>(`${this.root}/purchase-requests/${requestId}/purchase-orders`, body); }
  updateOrder(id: number, body: UpdateOrderBody) { return this.http.put<OrderDto>(`${this.root}/purchase-orders/${id}`, body); }
  approveOrder(id: number) { return this.http.post<OrderDto>(`${this.root}/purchase-orders/${id}/approve`, {}); }
  closeOrder(id: number, reason: string) { return this.http.post<OrderDto>(`${this.root}/purchase-orders/${id}/close`, { reason }); }
  cancelOrder(id: number, reason: string) { return this.http.post<OrderDto>(`${this.root}/purchase-orders/${id}/cancel`, { reason }); }
  discardOrder(id: number) { return this.http.delete<void>(`${this.root}/purchase-orders/${id}`); }

  // ---------- goods receipts ----------
  receipts(q: Q) { return this.http.get<PagedResult<ReceiptDto>>(`${this.root}/goods-receipts`, { params: toParams(q) }); }
  receipt(id: number) { return this.http.get<ReceiptDto>(`${this.root}/goods-receipts/${id}`); }
  createReceipt(orderId: number, body: CreateReceiptBody) { return this.http.post<ReceiptDto>(`${this.root}/purchase-orders/${orderId}/goods-receipts`, body); }
  cancelReceipt(id: number, reason: string) { return this.http.post<ReceiptDto>(`${this.root}/goods-receipts/${id}/cancel`, { reason }); }
}