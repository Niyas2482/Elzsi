import { DatePipe, JsonPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { environment } from '../../../../environments/environment';
import { toParams } from '../../../core/services/http-params';
import { messageFrom } from '../../../core/services/error-message';
import { Pager } from '../../../shared/components/pager/pager';

interface AuditLogDto {
  id: number; action: string; entityType: string; entityId: number | null;
  userId: number | null; userName: string | null; oldValues: string | null;
  newValues: string | null; createdAt: string;
}
interface PagedResult<T> { items: T[]; totalCount: number; page: number; pageSize: number; }

@Component({
  selector: 'app-audit-log-page',
  imports: [DatePipe, Pager],
  templateUrl: './audit-log-page.html',
})
export class AuditLogPage {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly root = environment.apiBaseUrl;

  readonly items   = signal<AuditLogDto[]>([]);
  readonly total   = signal(0);
  readonly loading = signal(true);
  readonly error   = signal('');
  readonly expanded = signal<number | null>(null);

  readonly page       = signal(1);
  readonly search     = signal('');
  readonly entityType = signal('');
  readonly action     = signal('');
  readonly from       = signal('');
  readonly to         = signal('');

  readonly hasFilters = computed(() => !!this.search() || !!this.entityType() || !!this.action() || !!this.from() || !!this.to());
  readonly entityTypes = ['User','Project','Client','Worker','Expense','PurchaseRequest','PurchaseOrder','GoodsReceipt','SupplierBill','ClientInvoice','PettyCashAccount','PettyCashTransaction','SiteReport'];

  private searchTimer = 0;

  constructor() { void this.load(); }

  async load(): Promise<void> {
    this.loading.set(true); this.error.set('');
    try {
      const r = await firstValueFrom(this.http.get<PagedResult<AuditLogDto>>(
        `${this.root}/audit-logs`,
        { params: toParams({ page: this.page(), pageSize: 25, search: this.search() || undefined, entityType: this.entityType() || undefined, action: this.action() || undefined, from: this.from() || undefined, to: this.to() || undefined }) }
      ));
      this.items.set(r.items); this.total.set(r.totalCount);
    } catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  onSearch(e: Event): void {
    this.search.set((e.target as HTMLInputElement).value); this.page.set(1);
    clearTimeout(this.searchTimer); this.searchTimer = window.setTimeout(() => void this.load(), 350);
  }
  setFilter(sig: (v: string) => void, e: Event): void { sig((e.target as HTMLSelectElement | HTMLInputElement).value); this.page.set(1); void this.load(); }
  clearFilters(): void { this.search.set(''); this.entityType.set(''); this.action.set(''); this.from.set(''); this.to.set(''); this.page.set(1); void this.load(); }
  goPage(p: number): void { this.page.set(p); void this.load(); }

  toggleExpand(id: number): void { this.expanded.set(this.expanded() === id ? null : id); }

  prettyJson(s: string | null): string {
    if (!s) return '–';
    try { return JSON.stringify(JSON.parse(s), null, 2); } catch { return s; }
  }
}