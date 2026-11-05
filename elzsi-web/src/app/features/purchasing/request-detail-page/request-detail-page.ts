import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { PurchasingApi } from '../purchasing.api';
import { Comparison, OrderDto, OrderingLineDto, QuotationDto, RequestDto } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';

type Panel = 'approve' | 'reject' | 'cancel' | null;

@Component({
  selector: 'app-request-detail-page',
  imports: [RouterLink, DatePipe, DecimalPipe, CurrencyPipe, ConfirmDialog, PurchasingBadge],
  templateUrl: './request-detail-page.html',
})
export class RequestDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly request = signal<RequestDto | null>(null);
  readonly quotes = signal<QuotationDto[]>([]);
  readonly comparison = signal<Comparison | null>(null);
  readonly orders = signal<OrderDto[]>([]);
  readonly remaining = signal<OrderingLineDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly showCompare = signal(false);
  readonly panel = signal<Panel>(null);
  readonly note = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canManage = computed(() => this.auth.hasPermission('purchasing.manage'));

  // An order can be placed while the request is approved (or already ordered) and something is still free.
  readonly canOrder = computed(() => {
    const r = this.request();
    return !!r && this.canManage() && (r.status === 'Approved' || r.status === 'Ordered') && !r.projectCompleted
      && this.remaining().some((x) => x.remainingQuantity > 0);
  });
  readonly leftToOrder = computed(() => this.remaining().filter((x) => x.remainingQuantity > 0).length);

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.panel.set(null);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Request not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;
    try {
      await this.refresh();
    } catch (e) {
      this.request.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const r = await firstValueFrom(this.api.request(this.id));
    this.request.set(r);

    // Prices of competing suppliers, and what is left to order, are only for people with purchasing.manage.
    if (this.canManage() && r.quotationCount > 0) {
      try {
        const [q, c] = await Promise.all([firstValueFrom(this.api.quotations(r.id)), firstValueFrom(this.api.comparison(r.id))]);
        this.quotes.set(q);
        this.comparison.set(c);
      } catch {
        this.quotes.set([]);
        this.comparison.set(null);
      }
    } else {
      this.quotes.set([]);
      this.comparison.set(null);
    }

    // Orders on this request are visible to everyone who can see the request (managers see no prices).
    try {
      this.orders.set((await firstValueFrom(this.api.orders({ purchaseRequestId: r.id, pageSize: 50, sortBy: 'number', sortDir: 'asc' }))).items);
    } catch {
      this.orders.set([]);
    }
    if (this.canManage() && (r.status === 'Approved' || r.status === 'Ordered')) {
      try { this.remaining.set(await firstValueFrom(this.api.remaining(r.id))); } catch { this.remaining.set([]); }
    } else {
      this.remaining.set([]);
    }
  }

  /** Runs an action, then reloads. On a failure it shows the message and reloads too. */
  private async run(action: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    try {
      await action();
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      try { await this.refresh(); } catch (e) { this.error.set(messageFrom(e)); }
      this.busy.set(false);
    }
  }

  // ---- the request ----
  async submit(): Promise<void> {
    const r = this.request();
    if (!r || this.busy()) return;
    const ok = await this.dialog().ask({ title: 'Submit this request?', message: 'It goes to the approver. You cannot edit it unless it is rejected.', confirmLabel: 'Submit' });
    if (!ok) return;
    await this.run(async () => { await firstValueFrom(this.api.submitRequest(r.id)); this.toast.success('Request submitted for approval.'); });
  }

  async reopen(): Promise<void> {
    const r = this.request();
    if (!r || this.busy()) return;
    await this.run(async () => { await firstValueFrom(this.api.reopenRequest(r.id)); this.toast.success('The request is a draft again. Fix it and submit it.'); });
  }

  async discard(): Promise<void> {
    const r = this.request();
    if (!r || this.busy()) return;
    const ok = await this.dialog().ask({ title: 'Discard this draft?', message: 'The draft is deleted. A submitted request can never be deleted.', confirmLabel: 'Discard draft', danger: true });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.discardRequest(r.id));
      this.toast.success('Draft discarded.');
      await this.router.navigate([this.base(), 'purchasing', 'requests']);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  startPanel(p: Panel): void { this.panel.set(p); this.note.set(''); }
  onNote(e: Event): void { this.note.set((e.target as HTMLTextAreaElement).value); }

  async confirmPanel(): Promise<void> {
    const p = this.panel();
    const r = this.request();
    const note = this.note().trim();
    if (!p || !r || this.busy()) return;
    if (p === 'reject' && !note) { this.toast.error('Say why the request is rejected.'); return; }
    if (p === 'cancel' && note.length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }

    await this.run(async () => {
      if (p === 'approve') await firstValueFrom(this.api.approveRequest(r.id, note || null));
      else if (p === 'reject') await firstValueFrom(this.api.rejectRequest(r.id, note));
      else await firstValueFrom(this.api.cancelRequest(r.id, note));
      this.panel.set(null);
      this.toast.success(p === 'approve' ? 'Request approved.' : p === 'reject' ? 'Request rejected.' : 'Request cancelled.');
    });
  }

  // ---- quotations ----
  async select(q: QuotationDto): Promise<void> {
    if (this.busy()) return;
    await this.run(async () => { await firstValueFrom(this.api.selectQuotation(q.id)); this.toast.success(`${q.supplierName} is now the selected quotation.`); });
  }

  async unselect(q: QuotationDto): Promise<void> {
    if (this.busy()) return;
    await this.run(async () => { await firstValueFrom(this.api.unselectQuotation(q.id)); this.toast.success('Quotation unselected.'); });
  }

  async remove(q: QuotationDto): Promise<void> {
    if (this.busy()) return;
    const ok = await this.dialog().ask({ title: `Delete the quotation of ${q.supplierName}?`, message: 'The quotation and its prices are deleted.', confirmLabel: 'Delete quotation', danger: true });
    if (!ok) return;
    await this.run(async () => { await firstValueFrom(this.api.deleteQuotation(q.id)); this.toast.success('Quotation deleted.'); });
  }
}