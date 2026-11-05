import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { ManagerDto, ManagersApi } from '../managers.api';

@Component({
  selector: 'app-managers-page',
  imports: [RouterLink, Pager],
  templateUrl: './managers-page.html',
})
export class ManagersPage {
  private readonly api   = inject(ManagersApi);
  private readonly auth  = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly canManage = computed(() => this.auth.hasPermission('users.manage'));

  // list state
  readonly items   = signal<ManagerDto[]>([]);
  readonly total   = signal(0);
  readonly loading = signal(true);
  readonly error   = signal('');

  // filters
  readonly page     = signal(1);
  readonly search   = signal('');
  readonly isActive = signal<boolean | null>(null);
  private searchTimer = 0;

  readonly hasFilters = computed(() => !!this.search() || this.isActive() !== null);

  constructor() { void this.load(); }

  private async load(): Promise<void> {
    this.loading.set(true); this.error.set('');
    try {
      const r = await firstValueFrom(this.api.list(this.page(), this.search(), this.isActive()));
      this.items.set(r.items); this.total.set(r.totalCount);
    } catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  onSearch(e: Event): void {
    this.search.set((e.target as HTMLInputElement).value);
    this.page.set(1);
    clearTimeout(this.searchTimer);
    this.searchTimer = window.setTimeout(() => void this.load(), 350);
  }

  setStatus(e: Event): void {
    const v = (e.target as HTMLSelectElement).value;
    this.isActive.set(v === 'true' ? true : v === 'false' ? false : null);
    this.page.set(1); void this.load();
  }

  clearFilters(): void {
    this.search.set(''); this.isActive.set(null); this.page.set(1); void this.load();
  }

  goPage(p: number): void { this.page.set(p); void this.load(); }

  async toggleActive(mgr: ManagerDto): Promise<void> {
    if (mgr.isActive && !confirm(`Deactivate ${mgr.fullName}?\nThey will not be able to log in until reactivated.`)) return;
    try {
      mgr.isActive
        ? await firstValueFrom(this.api.deactivate(mgr.id))
        : await firstValueFrom(this.api.activate(mgr.id));
      this.toast.success(`${mgr.fullName} ${mgr.isActive ? 'deactivated' : 'activated'}.`);
      void this.load();
    } catch (e) { this.toast.error(messageFrom(e)); }
  }
}