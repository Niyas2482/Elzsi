import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { FinanceApi } from '../finance.api';
import { INVOICE_META, INVOICE_STATUSES } from '../finance.constants';
import { InvoiceDto, InvoiceStatus, ReceivablesDto } from '../finance.models';
import { InvoiceBadge } from '../invoice-badge/invoice-badge';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

interface Q { page: number; search: string; status: InvoiceStatus | ''; overdue: boolean; from: string; to: string; }

@Component({
  selector: 'app-invoices-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, Pager, InvoiceBadge, FinanceTabs],
  templateUrl: './invoices-page.html',
})
export class InvoicesPage {
  private readonly api   = inject(FinanceApi);
  private readonly auth  = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly canManage   = computed(() => this.auth.hasPermission('finance.manage'));
  readonly base        = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly statuses    = INVOICE_STATUSES;
  readonly statusLabel = (s: InvoiceStatus) => INVOICE_META[s].label;
  readonly receivables = signal<ReceivablesDto | null>(null);

  readonly list = new ListState<InvoiceDto, Q>({
    initial: { page: 1, search: '', status: '', overdue: false, from: '', to: '' },
    parse: p => ({
      page: intParam(p, 'page') ?? 1, search: textParam(p, 'search'),
      status: INVOICE_STATUSES.includes(p.get('status') as InvoiceStatus) ? p.get('status') as InvoiceStatus : '',
      overdue: p.get('overdue') === 'true',
      from: ISO_DATE.test(p.get('from') ?? '') ? p.get('from') as string : '',
      to:   ISO_DATE.test(p.get('to')   ?? '') ? p.get('to')   as string : '',
    }),
    load: q => this.api.invoices({ page: q.page, pageSize: 20, search: q.search, status: q.status || undefined, overdue: q.overdue || undefined, from: q.from || undefined, to: q.to || undefined }),
  });

  readonly hasFilters = computed(() => { const q = this.list.query(); return !!q.search || !!q.status || q.overdue || !!q.from || !!q.to; });

  constructor() {
    void firstValueFrom(this.api.receivables()).then(r => this.receivables.set(r)).catch(() => {});
  }

  onFrom(e: Event): void {
    const v = (e.target as HTMLInputElement).value; const q = this.list.query();
    if (v && q.to && v > q.to) { this.toast.error('From cannot be after To.'); (e.target as HTMLInputElement).value = q.from; return; }
    this.list.navigate({ from: v || null, page: null });
  }
  onTo(e: Event): void {
    const v = (e.target as HTMLInputElement).value; const q = this.list.query();
    if (v && q.from && v < q.from) { this.toast.error('To cannot be before From.'); (e.target as HTMLInputElement).value = q.to; return; }
    this.list.navigate({ to: v || null, page: null });
  }
  showOverdue(): void { this.list.navigate({ overdue: 'true', page: null }); }
}