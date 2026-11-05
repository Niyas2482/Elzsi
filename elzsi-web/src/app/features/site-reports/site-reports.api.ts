import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  CreateSiteReportBody, SiteReportDto, SiteReportEventDto, UpdateSiteReportBody, WorkforceSuggestion,
} from './site-report.models';

@Injectable({ providedIn: 'root' })
export class SiteReportsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/site-reports`;

  list(q: {
    page?: number; pageSize?: number; search?: string; projectId?: number | null; status?: string;
    mine?: boolean; sortBy?: string; sortDir?: string;
  }) {
    return this.http.get<PagedResult<SiteReportDto>>(this.url, { params: toParams(q) });
  }
  get(id: number) { return this.http.get<SiteReportDto>(`${this.url}/${id}`); }
  events(id: number) { return this.http.get<SiteReportEventDto[]>(`${this.url}/${id}/events`); }
  suggestion(projectId: number, date: string) {
    return this.http.get<WorkforceSuggestion>(`${this.url}/workforce-suggestion`, { params: { projectId, date } });
  }
  create(body: CreateSiteReportBody) { return this.http.post<SiteReportDto>(this.url, body); }
  update(id: number, body: UpdateSiteReportBody) { return this.http.put<SiteReportDto>(`${this.url}/${id}`, body); }
  submit(id: number) { return this.http.post<SiteReportDto>(`${this.url}/${id}/submit`, {}); }
  review(id: number, note: string | null) { return this.http.post<SiteReportDto>(`${this.url}/${id}/review`, { note }); }
  returnReport(id: number, note: string) { return this.http.post<SiteReportDto>(`${this.url}/${id}/return`, { note }); }
  discard(id: number) { return this.http.delete<void>(`${this.url}/${id}`); }
}