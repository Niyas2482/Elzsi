import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { FinanceApi } from '../finance.api';
import { RECEIPT_META, RECEIPT_STATUSES } from '../finance.constants';
import { ClientReceiptListDto, ClientReceiptStatus, PaymentMode } from '../finance.models';
import { MODE_LABEL } from '../finance.constants';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

interface Q { page: number; search: string; status: ClientReceiptStatus | ''; from: string; to: string; }

@Component({
  selector: 'app-client-receipts-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, Pager, FinanceTabs],
  templateUrl: './client-receipts-page.html',
})
export class ClientReceiptsPage {
  private readonly api   = inject(FinanceApi);
  private readonly auth  = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly canManage   = computed(() => this.auth.hasPermission('finance.manage'));
  readonly base        = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly statuses    = RECEIPT_STATUSES;
  readonly statusLabel = (s: ClientReceiptStatus) => RECEIPT_META[s].label;
  readonly modeLabel   = (m: PaymentMode) => MODE_LABEL[m];

  readonly list = new ListState<ClientReceiptListDto, Q>({
    initial: { page: 1, search: '', status: '', from: '', to: '' },
    parse: p => ({
      page: intParam(p, 'page') ?? 1, search: textParam(p, 'search'),
      status: RECEIPT_STATUSES.includes(p.get('status') as ClientReceiptStatus) ? p.get('status') as ClientReceiptStatus : '',
      from: ISO_DATE.test(p.get('from') ?? '') ? p.get('from') as string : '',
      to:   ISO_DATE.test(p.get('to')   ?? '') ? p.get('to')   as string : '',
    }),
    load: q => this.api.clientReceipts({ page: q.page, pageSize: 20, search: q.search, status: q.status || undefined, from: q.from || undefined, to: q.to || undefined }),
  });

  readonly hasFilters = computed(() => { const q = this.list.query(); return !!q.search || !!q.status || !!q.from || !!q.to; });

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
}