import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { PurchasingApi } from '../purchasing.api';
import { ReceiptDto } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';

@Component({
  selector: 'app-receipt-detail-page',
  imports: [RouterLink, DatePipe, DecimalPipe, PurchasingBadge],
  templateUrl: './receipt-detail-page.html',
})
export class ReceiptDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(PurchasingApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly receipt = signal<ReceiptDto | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly cancelling = signal(false);
  readonly reason = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canSeeStock = computed(() => this.auth.hasPermission('inventory.read'));

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.cancelling.set(false);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Receipt not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;
    try {
      this.receipt.set(await firstValueFrom(this.api.receipt(id)));
    } catch (e) {
      this.receipt.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  startCancel(): void { this.cancelling.set(true); this.reason.set(''); }
  onReason(e: Event): void { this.reason.set((e.target as HTMLTextAreaElement).value); }

  async confirmCancel(): Promise<void> {
    const r = this.receipt();
    const reason = this.reason().trim();
    if (!r || this.busy()) return;
    if (reason.length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.cancelReceipt(r.id, reason));
      this.cancelling.set(false);
      this.toast.success('Receipt cancelled. The stock was taken back out of the store.');
    } catch (e) {
      // For example "not enough stock": the received goods have already been used.
      this.toast.error(messageFrom(e));
    } finally {
      try { this.receipt.set(await firstValueFrom(this.api.receipt(this.id))); } catch { /* the page keeps what it has */ }
      this.busy.set(false);
    }
  }
}