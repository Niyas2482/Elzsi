import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { PurchasingApi } from '../purchasing.api';
import { OrderDto, OrderLineDto, ReceiptDto } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';

type Panel = 'close' | 'cancel' | null;

@Component({
  selector: 'app-order-detail-page',
  imports: [RouterLink, DatePipe, DecimalPipe, CurrencyPipe, ConfirmDialog, ProgressBar, PurchasingBadge],
  templateUrl: './order-detail-page.html',
})
export class OrderDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required(ConfirmDialog);
  
  readonly canBill = computed(() => this.auth.hasPermission('finance.manage'));
  readonly order = signal<OrderDto | null>(null);
  readonly receipts = signal<ReceiptDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly panel = signal<Panel>(null);
  readonly reason = signal('');
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  percent(l: OrderLineDto): number {
    return l.orderedQuantity > 0 ? Math.min(100, (l.acceptedQuantity / l.orderedQuantity) * 100) : 0;
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.panel.set(null);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Order not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;
    try {
      await this.refresh();
    } catch (e) {
      this.order.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const [o, g] = await Promise.all([
      firstValueFrom(this.api.order(this.id)),
      firstValueFrom(this.api.receipts({ purchaseOrderId: this.id, pageSize: 50, sortBy: 'date' })),
    ]);
    this.order.set(o);
    this.receipts.set(g.items);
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

  async approve(): Promise<void> {
    const o = this.order();
    if (!o || this.busy()) return;
    const ok = await this.dialog().ask({
      title: 'Approve this order?',
      message: 'Goods can then be received against it. The prices and lines can no longer be edited.',
      confirmLabel: 'Approve order',
    });
    if (!ok) return;
    await this.run(async () => { await firstValueFrom(this.api.approveOrder(o.id)); this.toast.success('Order approved.'); });
  }

  async discard(): Promise<void> {
    const o = this.order();
    if (!o || this.busy()) return;
    const ok = await this.dialog().ask({
      title: 'Discard this draft order?',
      message: 'The draft is deleted and its quantities go back to the request.',
      confirmLabel: 'Discard draft',
      danger: true,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.discardOrder(o.id));
      this.toast.success('Draft order discarded.');
      await this.router.navigate([this.base(), 'purchasing', 'orders']);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  startPanel(p: Panel): void { this.panel.set(p); this.reason.set(''); }
  onReason(e: Event): void { this.reason.set((e.target as HTMLTextAreaElement).value); }

  async confirmPanel(): Promise<void> {
    const p = this.panel();
    const o = this.order();
    const reason = this.reason().trim();
    if (!p || !o || this.busy()) return;
    if (reason.length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }

    await this.run(async () => {
      if (p === 'close') await firstValueFrom(this.api.closeOrder(o.id, reason));
      else await firstValueFrom(this.api.cancelOrder(o.id, reason));
      this.panel.set(null);
      this.toast.success(p === 'close' ? 'Order closed. What never arrived can be ordered again.' : 'Order cancelled.');
    });
  }
}