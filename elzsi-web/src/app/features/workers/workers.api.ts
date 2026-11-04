import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import {
  AssignmentDto, CreateWorkerBody, UpdateWorkerBody, WorkerDto, WorkerListQuery, WorkerStatus,
} from './worker.models';

@Injectable({ providedIn: 'root' })
export class WorkersApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/workers`;

  list(q: Partial<WorkerListQuery> = {}) {
    let params = new HttpParams().set('page', q.page ?? 1).set('pageSize', q.pageSize ?? 20);
    if (q.search) params = params.set('search', q.search);
    if (q.status) params = params.set('status', q.status);
    if (q.tradeId) params = params.set('tradeId', q.tradeId);
    if (q.projectId) params = params.set('projectId', q.projectId);
    if (q.sortBy) params = params.set('sortBy', q.sortBy).set('sortDir', q.sortDir ?? 'asc');
    return this.http.get<PagedResult<WorkerDto>>(this.url, { params });
  }

  get(id: number) {
    return this.http.get<WorkerDto>(`${this.url}/${id}`);
  }

  create(body: CreateWorkerBody) {
    return this.http.post<WorkerDto>(this.url, body);
  }

  update(id: number, body: UpdateWorkerBody) {
    return this.http.put<WorkerDto>(`${this.url}/${id}`, body);
  }

  changeStatus(id: number, status: WorkerStatus, leavingDate: string | null) {
    return this.http.post<WorkerDto>(`${this.url}/${id}/status`, { status, leavingDate });
  }

  assignments(id: number) {
    return this.http.get<AssignmentDto[]>(`${this.url}/${id}/assignments`);
  }

  addAssignment(id: number, projectId: number, fromDate: string, toDate: string | null) {
    return this.http.post<void>(`${this.url}/${id}/assignments`, { projectId, fromDate, toDate });
  }

  endAssignment(id: number, assignmentId: number, toDate: string) {
    return this.http.post<void>(`${this.url}/${id}/assignments/${assignmentId}/end`, { toDate });
  }
}