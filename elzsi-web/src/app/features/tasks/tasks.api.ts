import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import {
  AssigneeOptions, CreateTaskBody, TaskDto, TaskListQuery, TaskStatus, TaskSummary, UpdateTaskBody,
} from './task.models';

@Injectable({ providedIn: 'root' })
export class TasksApi {
  private readonly http = inject(HttpClient);
  private readonly url = `${environment.apiBaseUrl}/tasks`;

  list(q: Partial<TaskListQuery> = {}) {
    let params = new HttpParams().set('page', q.page ?? 1).set('pageSize', q.pageSize ?? 20);
    if (q.search) params = params.set('search', q.search);
    if (q.status) params = params.set('status', q.status);
    if (q.priority) params = params.set('priority', q.priority);
    if (q.projectId) params = params.set('projectId', q.projectId);
    if (q.level === 'top') params = params.set('topLevel', true);
    if (q.level === 'sub') params = params.set('topLevel', false);
    if (q.overdue) params = params.set('overdue', true);
    if (q.sortBy) params = params.set('sortBy', q.sortBy).set('sortDir', q.sortDir ?? 'asc');
    return this.http.get<PagedResult<TaskDto>>(this.url, { params });
  }

  summary() {
    return this.http.get<TaskSummary>(`${this.url}/summary`);
  }

  options(projectId: number) {
    return this.http.get<AssigneeOptions>(`${this.url}/assignee-options`, { params: { projectId } });
  }

  get(id: number) {
    return this.http.get<TaskDto>(`${this.url}/${id}`);
  }

  subTasks(id: number) {
    return this.http.get<TaskDto[]>(`${this.url}/${id}/subtasks`);
  }

  create(body: CreateTaskBody) {
    return this.http.post<TaskDto>(this.url, body);
  }

  update(id: number, body: UpdateTaskBody) {
    return this.http.put<TaskDto>(`${this.url}/${id}`, body);
  }

  changeStatus(id: number, status: TaskStatus) {
    return this.http.post<TaskDto>(`${this.url}/${id}/status`, { status });
  }

  updateProgress(id: number, progressPercent: number) {
    return this.http.post<TaskDto>(`${this.url}/${id}/progress`, { progressPercent });
  }

  remove(id: number) {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}