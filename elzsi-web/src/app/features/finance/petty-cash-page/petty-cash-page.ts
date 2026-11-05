import { CurrencyPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { FinanceTabs } from '../finance-tabs/finance-tabs';
import { PettyCashApi } from '../petty-cash.api';
import { PettyCashAccountDto } from '../petty-cash.models';

@Component({
  selector: 'app-petty-cash-page',
  imports: [RouterLink, CurrencyPipe, Pager, FinanceTabs],
  templateUrl: './petty-cash-page.html',
})
export class PettyCashPage {
  private readonly api   = inject(PettyCashApi);
  private readonly auth  = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly canManage = computed(() => this.auth.hasPermission('pettycash.manage'));
  readonly base      = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  readonly items    = signal<PettyCashAccountDto[]>([]);
  readonly total    = signal(0);
  readonly loading  = signal(true);
  readonly error    = signal('');
  readonly page     = signal(1);
  readonly search   = signal('');
  readonly isActive = signal<boolean | null>(null);
  private searchTimer = 0;

  readonly hasFilters = computed(() => !!this.search() || this.isActive() !== null);

  constructor() { void this.load(); }

  async load(): Promise<void> {
    this.loading.set(true); this.error.set('');
    try {
      const r = await firstValueFrom(this.api.accounts({
        page: this.page(), pageSize: 20, search: this.search() || undefined,
        isActive: this.isActive() ?? undefined,
      }));
      this.items.set(r.items); this.total.set(r.totalCount);
    } catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  onSearch(e: Event): void {
    this.search.set((e.target as HTMLInputElement).value);
    this.page.set(1); clearTimeout(this.searchTimer);
    this.searchTimer = window.setTimeout(() => void this.load(), 350);
  }
  setActive(e: Event): void {
    const v = (e.target as HTMLSelectElement).value;
    this.isActive.set(v === 'true' ? true : v === 'false' ? false : null);
    this.page.set(1); void this.load();
  }
  clearFilters(): void { this.search.set(''); this.isActive.set(null); this.page.set(1); void this.load(); }
  goPage(p: number): void { this.page.set(p); void this.load(); }
}