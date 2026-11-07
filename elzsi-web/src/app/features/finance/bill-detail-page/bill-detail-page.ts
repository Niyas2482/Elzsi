
import { CommonModule, CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { FinanceApi } from '../finance.api';
import { MODE_LABEL, PAYMENT_MODES, newKey } from '../finance.constants';
import { BillDto, PaymentMode } from '../finance.models';
import { BillBadge } from '../bill-badge/bill-badge';

type Panel = 'cancel' | 'pay' | null;

@Component({
  selector: 'app-bill-detail-page',
  imports: [CommonModule, RouterLink, DatePipe, CurrencyPipe, DecimalPipe, BillBadge],
  templateUrl: './bill-detail-page.html'
})
export class BillDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(FinanceApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly bill = signal<BillDto | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly panel = signal<Panel>(null);
  readonly cancelReason = signal('');
  readonly payAmount = signal<number | null>(null);
  readonly payDate = signal('');
  readonly payMode = signal<PaymentMode>('Bank');
  readonly payRef = signal('');
  readonly payNotes = signal('');
  readonly payKey = signal(newKey());

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly modes = PAYMENT_MODES;
  readonly modeLabel = (m: PaymentMode) => MODE_LABEL[m];
  readonly maxPay = computed(() => {
    const b = this.bill();
    return b ? b.grandTotal - b.paidAmount : 0;
  });

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(p => void this.load(+(p.get('id') ?? 0)));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.panel.set(null);
    this.id = id;

    try {
      this.bill.set(await firstValueFrom(this.api.bill(id)));
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    try {
      this.bill.set(await firstValueFrom(this.api.bill(this.id)));
    } catch (e) {
      this.error.set(messageFrom(e));
    }
  }

  private async run(fn: () => Promise<void>): Promise<void> {
    this.busy.set(true);

    try {
      await fn();
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      await this.refresh();
      this.busy.set(false);
    }
  }

  async post(): Promise<void> {
    const b = this.bill();
    if (!b || this.busy()) return;

    if (!confirm('Post this bill? It will become a payable and cannot be edited.')) return;

    await this.run(async () => {
      await firstValueFrom(this.api.postBill(b.id));
      this.toast.success('Bill posted.');
    });
  }

  async discard(): Promise<void> {
    const b = this.bill();
    if (!b || this.busy()) return;

    if (!confirm('Discard this draft? It will be deleted.')) return;

    this.busy.set(true);

    try {
      await firstValueFrom(this.api.discardBill(b.id));
      this.toast.success('Draft discarded.');
      await this.router.navigate([this.base(), 'finance', 'bills']);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  startPanel(p: Panel): void {
    this.panel.set(p);
    this.cancelReason.set('');

    const b = this.bill();
    this.payAmount.set(b ? b.grandTotal - b.paidAmount : null);

    const now = new Date();
    const pad = (n: number) => String(n).padStart(2, '0');

    this.payDate.set(`${now.getFullYear()}-${pad(now.getMonth() + 1)}-${pad(now.getDate())}`);
    this.payMode.set('Bank');
    this.payRef.set('');
    this.payNotes.set('');
    this.payKey.set(newKey());
  }

  onVal(sig: (v: string) => void, e: Event) {
    sig((e.target as HTMLInputElement).value);
  }

  onPayAmount(e: Event) {
    const v = (e.target as HTMLInputElement).value;
    this.payAmount.set(v === '' ? null : +v);
  }

  onPayMode(e: Event) {
    this.payMode.set((e.target as HTMLSelectElement).value as PaymentMode);
  }

  async confirmCancel(): Promise<void> {
    const b = this.bill();
    const reason = this.cancelReason().trim();

    if (!b || this.busy()) return;

    if (reason.length < 5) {
      this.toast.error('Give a reason of at least 5 characters.');
      return;
    }

    await this.run(async () => {
      await firstValueFrom(this.api.cancelBill(b.id, reason));
      this.panel.set(null);
      this.toast.success('Bill cancelled.');
    });
  }

  async confirmPay(): Promise<void> {
    const b = this.bill();
    if (!b || this.busy()) return;

    const amount = this.payAmount();

    if (!amount || amount <= 0) {
      this.toast.error('Enter the payment amount.');
      return;
    }

    if (amount > this.maxPay()) {
      this.toast.error(`Cannot pay more than outstanding (${this.maxPay()}).`);
      return;
    }

    await this.run(async () => {
      await firstValueFrom(this.api.createPayment(b.id, {
        amount,
        paymentDate: this.payDate(),
        mode: this.payMode(),
        referenceNumber: this.payRef().trim() || null,
        notes: this.payNotes().trim() || null,
        idempotencyKey: this.payKey()
      }));

      this.panel.set(null);
      this.toast.success('Payment posted.');
    });
  }

  async cancelPayment(paymentId: number): Promise<void> {
    if (this.busy()) return;

    const reason = prompt('Reason for cancelling this payment (required, at least 5 characters):');

    if (!reason || reason.trim().length < 5) {
      this.toast.error('Give a reason of at least 5 characters.');
      return;
    }

    this.busy.set(true);

    try {
      await firstValueFrom(this.api.cancelPayment(paymentId, reason.trim()));
      this.toast.success('Payment cancelled.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      await this.refresh();
      this.busy.set(false);
    }
  }
}
