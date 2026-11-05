import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { DatePipe, KeyValuePipe } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../environments/environment';

interface HealthReport { status: string; results: Record<string, { status: string; description?: string; duration?: string; }>; }

@Component({
  selector: 'app-system-status-page',
  imports: [DatePipe, KeyValuePipe],
  templateUrl: './system-status-page.html',
})
export class SystemStatusPage {
  private readonly http = inject(HttpClient);

  readonly health   = signal<HealthReport | null>(null);
  readonly loading  = signal(false);
  readonly error    = signal('');
  readonly checked  = signal<Date | null>(null);

  readonly headers = signal<Record<string, string>>({});
  readonly headersLoading = signal(false);

  readonly securityHeaders = [
    { name: 'X-Content-Type-Options',  expected: 'nosniff',    tip: 'Stops the browser from guessing the content type.' },
    { name: 'X-Frame-Options',         expected: 'DENY',       tip: 'Prevents the app from being embedded in an iframe.' },
    { name: 'X-XSS-Protection',        expected: '1; mode=block', tip: 'Legacy XSS filter for older browsers.' },
    { name: 'Referrer-Policy',         expected: 'strict-origin-when-cross-origin', tip: 'Limits what is sent in the Referer header.' },
    { name: 'Content-Security-Policy', expected: null,         tip: 'Restricts what resources the browser can load.' },
  ];

  async checkHealth(): Promise<void> {
    this.loading.set(true); this.error.set('');
    try {
      const r = await firstValueFrom(
        this.http.get<HealthReport>(`${environment.apiBaseUrl.replace('/api', '')}/health`)
      );
      this.health.set(r); this.checked.set(new Date());
    } catch (e: any) {
      this.error.set(e?.message ?? 'Could not reach the health endpoint.');
    } finally { this.loading.set(false); }
  }

  statusClass(s: string): string {
    return s === 'Healthy' ? 'pill-ok' : s === 'Degraded' ? 'pill-warn' : 'pill-err';
  }
}