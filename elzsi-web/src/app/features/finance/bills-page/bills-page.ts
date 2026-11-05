import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { FinanceApi } from '../finance.api';
import { BILL_META, BILL_STATUSES } from '../finance.constants';
import { BillDto, BillStatus, PayablesDto } from '../finance.models';
import { BillBadge } from '../bill-badge/bill-badge';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

interface Q { page: number; search: string; status: BillStatus | ''; overdue: boolean; from: string; to: string; }

@Component({ selector: 'app-bills-page', imports: [RouterLink, DatePipe, CurrencyPipe, Pager, BillBadge, FinanceTabs], templateUrl: './bills-page.html' })
export class BillsPage {
  private readonly api    = inject(FinanceApi);
  private readonly auth   = inject(AuthService);
  private readonly toast  = inject(ToastService);
  private readonly router = inject(Router);

  readonly canManage  = computed(() => this.auth.hasPermission('finance.manage'));
  readonly base       = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly statuses   = BILL_STATUSES;
  readonly statusLabel = (s: BillStatus) => BILL_META[s].label;
  readonly payables   = signal<PayablesDto | null>(null);

  readonly list = new ListState<BillDto, Q>({
    initial: { page: 1, search: '', status: '', overdue: false, from: '', to: '' },
    parse: p => ({
      page: intParam(p, 'page') ?? 1, search: textParam(p, 'search'),
      status: BILL_STATUSES.includes(p.get('status') as BillStatus) ? p.get('status') as BillStatus : '',
      overdue: p.get('overdue') === 'true',
      from: ISO_DATE.test(p.get('from') ?? '') ? p.get('from') as string : '',
      to:   ISO_DATE.test(p.get('to')   ?? '') ? p.get('to')   as string : '',
    }),
    load: q => this.api.bills({ page: q.page, pageSize: 20, search: q.search, status: q.status || undefined, overdue: q.overdue || undefined, from: q.from || undefined, to: q.to || undefined }),
  });

  readonly hasFilters = computed(() => { const q = this.list.query(); return !!q.search || !!q.status || q.overdue || !!q.from || !!q.to; });

  constructor() { void firstValueFrom(this.api.payables()).then(p => this.payables.set(p)).catch(() => {}); }

  onFrom(e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    const q = this.list.query();
    if (v && q.to && v > q.to) { this.toast.error('From cannot be after To.'); (e.target as HTMLInputElement).value = q.from; return; }
    this.list.navigate({ from: v || null, page: null });
  }
  onTo(e: Event): void {
    const v = (e.target as HTMLInputElement).value;
    const q = this.list.query();
    if (v && q.from && v < q.from) { this.toast.error('To cannot be before From.'); (e.target as HTMLInputElement).value = q.to; return; }
    this.list.navigate({ to: v || null, page: null });
  }
  showOverdue(): void { this.list.navigate({ overdue: 'true', page: null }); }
}