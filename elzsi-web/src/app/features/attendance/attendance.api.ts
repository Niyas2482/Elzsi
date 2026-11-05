import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import {
  AttendanceDto, AttendanceListQuery, AttendanceSummary, BulkEntry, BulkResult, CorrectBody, CorrectionDto, DaySheet,
} from './attendance.models';

@Injectable({ providedIn: 'root' })
export class AttendanceApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/attendance`;

  list(q: Partial<AttendanceListQuery> = {}) {
    let params = new HttpParams().set('page', q.page ?? 1).set('pageSize', q.pageSize ?? 20);
    if (q.search) params = params.set('search', q.search);
    if (q.projectId) params = params.set('projectId', q.projectId);
    if (q.status) params = params.set('status', q.status);
    if (q.from) params = params.set('from', q.from);
    if (q.to) params = params.set('to', q.to);
    if (q.sortBy) params = params.set('sortBy', q.sortBy).set('sortDir', q.sortDir ?? 'asc');
    return this.http.get<PagedResult<AttendanceDto>>(this.url, { params });
  }

  get(id: number) {
    return this.http.get<AttendanceDto>(`${this.url}/${id}`);
  }

  corrections(id: number) {
    return this.http.get<CorrectionDto[]>(`${this.url}/${id}/corrections`);
  }

  daySheet(projectId: number, date: string) {
    return this.http.get<DaySheet>(`${this.url}/day-sheet`, { params: { projectId, date } });
  }

  bulk(projectId: number, attendanceDate: string, entries: BulkEntry[]) {
    return this.http.post<BulkResult>(`${this.url}/bulk`, { projectId, attendanceDate, entries });
  }

  correct(id: number, body: CorrectBody) {
    return this.http.put<AttendanceDto>(`${this.url}/${id}`, body);
  }

  summary(projectId: number, from: string, to: string) {
    return this.http.get<AttendanceSummary>(`${this.url}/summary`, { params: { projectId, from, to } });
  }

  exportCsv(projectId: number, from: string, to: string) {
    return this.http.get(`${this.url}/summary/export`, { params: { projectId, from, to }, responseType: 'blob' });
  }
}