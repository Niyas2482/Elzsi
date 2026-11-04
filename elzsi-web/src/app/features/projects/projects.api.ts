import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import {
  CreateProjectBody, ProjectDto, ProjectListQuery, ProjectMember, ProjectStatus, UpdateProjectBody,
} from './project.models';

@Injectable({ providedIn: 'root' })
export class ProjectsApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/projects`;

  list(q: Partial<ProjectListQuery> = {}) {
    let params = new HttpParams().set('page', q.page ?? 1).set('pageSize', q.pageSize ?? 20);
    if (q.search) params = params.set('search', q.search);
    if (q.status) params = params.set('status', q.status);
    if (q.sortBy) params = params.set('sortBy', q.sortBy).set('sortDir', q.sortDir ?? 'asc');
    return this.http.get<PagedResult<ProjectDto>>(this.url, { params });
  }

  get(id: number) {
    return this.http.get<ProjectDto>(`${this.url}/${id}`);
  }

  create(body: CreateProjectBody) {
    return this.http.post<ProjectDto>(this.url, body);
  }

  update(id: number, body: UpdateProjectBody) {
    return this.http.put<ProjectDto>(`${this.url}/${id}`, body);
  }

  changeStatus(id: number, status: ProjectStatus) {
    return this.http.post<ProjectDto>(`${this.url}/${id}/status`, { status });
  }

  members(id: number) {
    return this.http.get<ProjectMember[]>(`${this.url}/${id}/members`);
  }

  addMember(id: number, userId: number) {
    return this.http.post<void>(`${this.url}/${id}/members`, { userId });
  }

  removeMember(id: number, userId: number) {
    return this.http.delete<void>(`${this.url}/${id}/members/${userId}`);
  }
}