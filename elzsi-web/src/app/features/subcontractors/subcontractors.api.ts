import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  ContractDto, CreateContractBody, ContractStatus, SaveSubcontractorBody, SubcontractorDto,
  UpdateContractBody, VariationDto,
} from './subcontractor.models';

@Injectable({ providedIn: 'root' })
export class SubcontractorsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/subcontractors`;

  list(q: { page?: number; pageSize?: number; search?: string; isActive?: boolean; sortBy?: string; sortDir?: string }) {
    return this.http.get<PagedResult<SubcontractorDto>>(this.url, { params: toParams(q) });
  }
  get(id: number) { return this.http.get<SubcontractorDto>(`${this.url}/${id}`); }
  create(body: SaveSubcontractorBody) { return this.http.post<SubcontractorDto>(this.url, body); }
  update(id: number, body: SaveSubcontractorBody) { return this.http.put<SubcontractorDto>(`${this.url}/${id}`, body); }
  deactivate(id: number) { return this.http.post<void>(`${this.url}/${id}/deactivate`, {}); }
  activate(id: number) { return this.http.post<void>(`${this.url}/${id}/activate`, {}); }
}

@Injectable({ providedIn: 'root' })
export class ContractsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/subcontract-contracts`;

  list(q: {
    page?: number; pageSize?: number; search?: string; projectId?: number | null; subcontractorId?: number | null;
    status?: string; sortBy?: string; sortDir?: string;
  }) {
    return this.http.get<PagedResult<ContractDto>>(this.url, { params: toParams(q) });
  }
  get(id: number) { return this.http.get<ContractDto>(`${this.url}/${id}`); }
  create(body: CreateContractBody) { return this.http.post<ContractDto>(this.url, body); }
  update(id: number, body: UpdateContractBody) { return this.http.put<ContractDto>(`${this.url}/${id}`, body); }
  changeStatus(id: number, status: ContractStatus) { return this.http.post<ContractDto>(`${this.url}/${id}/status`, { status }); }
  progress(id: number, completionPercent: number, rowVersion: string) {
    return this.http.post<ContractDto>(`${this.url}/${id}/progress`, { completionPercent, rowVersion });
  }
  variations(id: number) { return this.http.get<VariationDto[]>(`${this.url}/${id}/variations`); }
  propose(id: number, description: string, amount: number) {
    return this.http.post<VariationDto>(`${this.url}/${id}/variations`, { description, amount });
  }
  approve(id: number, variationId: number, note: string | null) {
    return this.http.post<VariationDto>(`${this.url}/${id}/variations/${variationId}/approve`, { note });
  }
  reject(id: number, variationId: number, note: string) {
    return this.http.post<VariationDto>(`${this.url}/${id}/variations/${variationId}/reject`, { note });
  }
}