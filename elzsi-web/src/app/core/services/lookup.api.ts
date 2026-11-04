import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { LookupItem, PagedResult } from '../models/common.models';

interface NamedClient { id: number; name: string; }
interface NamedUser { id: number; fullName: string; }

@Injectable({ providedIn: 'root' })
export class LookupApi {
  private readonly http = inject(HttpClient);
  private readonly base = environment.apiBaseUrl;

  clients() {
    return this.http
      .get<PagedResult<NamedClient>>(`${this.base}/clients`, { params: { isActive: true, pageSize: 100 } })
      .pipe(map((r): LookupItem[] => r.items.map((c) => ({ id: c.id, name: c.name }))));
  }

  /** Users who hold the Manager role. Needs the users.read permission (admin). */
  managers() {
    return this.http
      .get<PagedResult<NamedUser>>(`${this.base}/users`, { params: { role: 'Manager', isActive: true, pageSize: 100 } })
      .pipe(map((r): LookupItem[] => r.items.map((u) => ({ id: u.id, name: u.fullName }))));
  }

  /** All active users. Needs the users.read permission (admin). */
  users() {
    return this.http
      .get<PagedResult<NamedUser>>(`${this.base}/users`, { params: { isActive: true, pageSize: 100 } })
      .pipe(map((r): LookupItem[] => r.items.map((u) => ({ id: u.id, name: u.fullName }))));
  }
}