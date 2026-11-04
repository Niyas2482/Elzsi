import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';
import { LoginRequest, LoginResponse, Panel } from '../models/auth.models';

function readPanel(token?: string | null): Panel | null {
  if (!token) return null;
  try {
    const payload = JSON.parse(atob(token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/')));
    return payload.panel === 'Admin' || payload.panel === 'Manager' ? payload.panel : null;
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly base = `${environment.apiBaseUrl}/auth`;

  private readonly _session = signal<LoginResponse | null>(null);
  private lastPanel: Panel = 'Admin';
  private refreshing: Promise<boolean> | null = null;

  readonly session = this._session.asReadonly();
  readonly isLoggedIn = computed(() => this._session() !== null);
  readonly user = computed(() => this._session()?.user ?? null);
  readonly permissions = computed(() => this._session()?.permissions ?? []);
  readonly panel = computed<Panel | null>(() => readPanel(this._session()?.accessToken));

  get accessToken(): string | null {
    return this._session()?.accessToken ?? null;
  }

  hasPermission(code: string): boolean {
    return this.permissions().includes(code);
  }

  async login(panel: Panel, req: LoginRequest): Promise<void> {
    const url = panel === 'Admin' ? `${this.base}/admin/login` : `${this.base}/manager/login`;
    const res = await firstValueFrom(this.http.post<LoginResponse>(url, req));
    this.lastPanel = panel;
    this._session.set(res);
  }

  /** Uses the refresh cookie to get a new access token. Safe to call many times at once. */
  refresh(): Promise<boolean> {
    this.refreshing ??= firstValueFrom(this.http.post<LoginResponse | null>(`${this.base}/refresh`, {}))
      .then((res) => {
        if (!res) {                       // 204: nobody is signed in
          this._session.set(null);
          return false;
        }
        this.lastPanel = readPanel(res.accessToken) ?? this.lastPanel;
        this._session.set(res);
        return true;
      })
      .catch(() => {
        this._session.set(null);
        return false;
      })
      .finally(() => {
        this.refreshing = null;
      });
    return this.refreshing;
  }

  async logout(): Promise<void> {
    const panel = this.panel() ?? this.lastPanel;
    try {
      await firstValueFrom(this.http.post(`${this.base}/logout`, {}));
    } catch {
      /* we sign out locally either way */
    }
    this._session.set(null);
    await this.router.navigateByUrl(this.loginUrl(panel));
  }

  /** Called when the session cannot be renewed. */
  sessionExpired(): void {
    const panel = this.panel() ?? this.lastPanel;
    this._session.set(null);
    void this.router.navigateByUrl(this.loginUrl(panel));
  }

  private loginUrl(panel: Panel): string {
    return panel === 'Manager' ? '/manager/login' : '/admin/login';
  }
}