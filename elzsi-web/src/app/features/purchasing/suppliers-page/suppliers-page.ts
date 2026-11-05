import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { Pager } from '../../../shared/components/pager/pager';
import { PurchasingApi } from '../purchasing.api';
import { SupplierDto } from '../purchasing.models';
import { PurchasingTabs } from '../purchasing-tabs/purchasing-tabs';

interface Q { page: number; search: string; active: boolean; sort: string; }

@Component({
  selector: 'app-suppliers-page',
  imports: [RouterLink, Pager, ConfirmDialog, PurchasingTabs],
  templateUrl: './suppliers-page.html',
})
export class SuppliersPage {
  // Declared before `list`: the list starts loading as soon as it is created.
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly sortOptions = [
    { value: '', text: 'Name A to Z' },
    { value: 'name:desc', text: 'Name Z to A' },
    { value: 'createdat:desc', text: 'Newest first' },
  ];

  readonly list = new ListState<SupplierDto, Q>({
    initial: { page: 1, search: '', active: true, sort: '' },
    parse: (p) => ({
      page: intParam(p, 'page') ?? 1,
      search: textParam(p, 'search'),
      active: p.get('active') !== 'false',
      sort: this.sortOptions.some((o) => o.value === p.get('sort')) ? (p.get('sort') as string) : '',
    }),
    load: (q) => {
      const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
      return this.api.suppliers({ page: q.page, pageSize: 20, search: q.search, isActive: q.active, sortBy, sortDir });
    },
  });

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canManage = computed(() => this.auth.hasPermission('purchasing.manage'));
  readonly hasFilters = computed(() => !!this.list.query().search || !this.list.query().active);
  readonly busy = signal(false);

  async toggle(s: SupplierDto): Promise<void> {
    if (this.busy()) return;
    const ok = await this.dialog().ask({
      title: s.isActive ? 'Switch this supplier off?' : 'Switch this supplier on?',
      message: s.isActive
        ? 'It cannot be chosen for new quotations or orders. Existing ones keep working.'
        : 'It can be chosen for new quotations and orders again.',
      confirmLabel: s.isActive ? 'Switch off' : 'Switch on',
      danger: s.isActive,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(s.isActive ? this.api.deactivateSupplier(s.id) : this.api.activateSupplier(s.id));
      this.toast.success(s.isActive ? 'Supplier switched off.' : 'Supplier switched on.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
      this.list.retry();
    }
  }
}