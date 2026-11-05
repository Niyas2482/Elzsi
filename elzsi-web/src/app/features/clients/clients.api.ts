import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';

export interface ClientDto {
  id: number;
  name: string;
  contactPerson: string | null;
  phone: string | null;
  email: string | null;
  gstNumber: string | null;
  address: string | null;
  isActive: boolean;
  projectCount: number;
}

export interface SaveClientDto {
  name: string;
  contactPerson?: string | null;
  phone?: string | null;
  email?: string | null;
  gstNumber?: string | null;
  address?: string | null;
}

export interface ClientListQuery {
  search?: string;
  isActive?: boolean;
  page?: number;
  pageSize?: number;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

@Injectable({ providedIn: 'root' })
export class ClientsApi {
  private readonly http = inject(HttpClient);
  private readonly root = `${environment.apiBaseUrl}/clients`;

  list(q: ClientListQuery = {}) {
    let params = new HttpParams();
    if (q.search)    params = params.set('search',   q.search);
    if (q.isActive !== undefined) params = params.set('isActive', String(q.isActive));
    if (q.page)      params = params.set('page',     String(q.page));
    if (q.pageSize)  params = params.set('pageSize', String(q.pageSize ?? 25));
    return this.http.get<PagedResult<ClientDto>>(this.root, { params });
  }

  get(id: number) {
    return this.http.get<ClientDto>(`${this.root}/${id}`);
  }

  create(dto: SaveClientDto) {
    return this.http.post<ClientDto>(this.root, dto);
  }

  update(id: number, dto: SaveClientDto) {
    return this.http.put<ClientDto>(`${this.root}/${id}`, dto);
  }

  activate(id: number) {
    return this.http.post<void>(`${this.root}/${id}/activate`, {});
  }

  deactivate(id: number) {
    return this.http.post<void>(`${this.root}/${id}/deactivate`, {});
  }
}