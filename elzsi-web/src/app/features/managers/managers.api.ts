import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';

export interface ManagerDto {
  id: number;
  fullName: string;
  email: string;
  phone: string | null;
  isActive: boolean;
  roles: string[];
  assignedProjectCount: number;
  createdAt: string;
}

export interface CreateManagerBody {
  fullName: string;
  email: string;
  phone: string | null;
  password: string;
  roles: ['Manager'];
  isActive: boolean;
}

export interface UpdateManagerBody {
  fullName: string;
  email: string;
  phone: string | null;
  isActive: boolean;
  roles: ['Manager'];
  newPassword?: string;
}

@Injectable({ providedIn: 'root' })
export class ManagersApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  list(page: number, search: string, isActive: boolean | null) {
    return this.http.get<PagedResult<ManagerDto>>(`${this.root}/users`, {
      params: toParams({ page, pageSize: 20, search: search || undefined, isActive: isActive ?? undefined, role: 'Manager' }),
    });
  }

  get(id: number) {
    return this.http.get<ManagerDto>(`${this.root}/users/${id}`);
  }

  create(body: CreateManagerBody) {
    return this.http.post<ManagerDto>(`${this.root}/users`, body);
  }

  update(id: number, body: UpdateManagerBody) {
    return this.http.put<ManagerDto>(`${this.root}/users/${id}`, body);
  }

  activate(id: number) {
    return this.http.post<void>(`${this.root}/users/${id}/activate`, {});
  }

  deactivate(id: number) {
    return this.http.post<void>(`${this.root}/users/${id}/deactivate`, {});
  }
}