import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { FinanceApi } from '../finance.api';
import { MODE_LABEL, PAYMENT_MODES, newKey } from '../finance.constants';
import { InvoiceDto, PaymentMode } from '../finance.models';
import { InvoiceBadge } from '../invoice-badge/invoice-badge';

type Panel = 'cancel' | 'receive' | null;

@Component({
  selector: 'app-invoice-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, DecimalPipe, InvoiceBadge],
  templateUrl: './invoice-detail-page.html',
})
export class InvoiceDetailPage {
  private readonly route  = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api    = inject(FinanceApi);
  private readonly auth   = inject(AuthService);
  private readonly toast  = inject(ToastService);

  readonly invoice     = signal<InvoiceDto | null>(null);
  readonly loading     = signal(true);
  readonly error       = signal('');
  readonly busy        = signal(false);
  readonly panel       = signal<Panel>(null);
  readonly cancelReason = signal('');
  readonly recAmount   = signal<number | null>(null);
  readonly recDate     = signal('');
  readonly recMode     = signal<PaymentMode>('Bank');
  readonly recRef      = signal('');
  readonly recNotes    = signal('');
  readonly recKey      = signal(newKey());
  readonly base        = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly modes       = PAYMENT_MODES;
  readonly modeLabel   = (m: PaymentMode) => MODE_LABEL[m];
  readonly maxRec      = computed(() => { const inv = this.invoice(); return inv ? inv.grandTotal - inv.receivedAmount : 0; });
  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(p => void this.load(+(p.get('id') ?? 0)));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true); this.error.set(''); this.panel.set(null); this.id = id;
    try { this.invoice.set(await firstValueFrom(this.api.invoice(id))); }
    catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  private async refresh(): Promise<void> {
    try { this.invoice.set(await firstValueFrom(this.api.invoice(this.id))); }
    catch (e) { this.error.set(messageFrom(e)); }
  }

  private async run(fn: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    try { await fn(); } catch (e) { this.toast.error(messageFrom(e)); }
    finally { await this.refresh(); this.busy.set(false); }
  }

  async post(): Promise<void> {
    const inv = this.invoice(); if (!inv || this.busy()) return;
    if (!confirm('Post this invoice? It will become a receivable and cannot be edited.')) return;
    await this.run(async () => { await firstValueFrom(this.api.postInvoice(inv.id)); this.toast.success('Invoice posted.'); });
  }

  async discard(): Promise<void> {
    const inv = this.invoice(); if (!inv || this.busy()) return;
    if (!confirm('Discard this draft invoice? It will be permanently deleted.')) return;
    this.busy.set(true);
    try {
      await firstValueFrom(this.api.discardInvoice(inv.id));
      this.toast.success('Draft discarded.');
      await this.router.navigate([this.base(), 'finance', 'invoices']);
    } catch (e) { this.toast.error(messageFrom(e)); }
    finally { this.busy.set(false); }
  }

  startPanel(p: Panel): void {
    this.panel.set(p); this.cancelReason.set('');
    const inv = this.invoice();
    this.recAmount.set(inv ? inv.grandTotal - inv.receivedAmount : null);
    const now = new Date(); const pad = (n: number) => String(n).padStart(2, '0');
    this.recDate.set(`${now.getFullYear()}-${pad(now.getMonth()+1)}-${pad(now.getDate())}`);
    this.recMode.set('Bank'); this.recRef.set(''); this.recNotes.set(''); this.recKey.set(newKey());
  }

  onVal(sig: (v: string) => void, e: Event) { sig((e.target as HTMLInputElement).value); }
  onRecAmount(e: Event) { const v = (e.target as HTMLInputElement).value; this.recAmount.set(v === '' ? null : +v); }
  onRecMode(e: Event)   { this.recMode.set((e.target as HTMLSelectElement).value as PaymentMode); }

  async confirmCancel(): Promise<void> {
    const inv = this.invoice(); const reason = this.cancelReason().trim();
    if (!inv || this.busy()) return;
    if (reason.length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }
    await this.run(async () => {
      await firstValueFrom(this.api.cancelInvoice(inv.id, reason));
      this.panel.set(null); this.toast.success('Invoice cancelled.');
    });
  }

  async confirmReceive(): Promise<void> {
    const inv = this.invoice(); if (!inv || this.busy()) return;
    const amount = this.recAmount();
    if (!amount || amount <= 0) { this.toast.error('Enter the receipt amount.'); return; }
    if (amount > this.maxRec()) { this.toast.error(`Cannot record more than outstanding (${this.maxRec()}).`); return; }
    await this.run(async () => {
      await firstValueFrom(this.api.createClientReceipt(inv.id, {
        amount, receiptDate: this.recDate(), mode: this.recMode(),
        referenceNumber: this.recRef().trim() || null,
        notes: this.recNotes().trim() || null,
        idempotencyKey: this.recKey(),
      }));
      this.panel.set(null); this.toast.success('Receipt recorded.');
    });
  }

  async cancelReceipt(receiptId: number): Promise<void> {
    if (this.busy()) return;
    const reason = prompt('Reason for cancelling this receipt (required, at least 5 characters):');
    if (!reason || reason.trim().length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }
    this.busy.set(true);
    try { await firstValueFrom(this.api.cancelClientReceipt(receiptId, reason.trim())); this.toast.success('Receipt cancelled.'); }
    catch (e) { this.toast.error(messageFrom(e)); }
    finally { await this.refresh(); this.busy.set(false); }
  }
}