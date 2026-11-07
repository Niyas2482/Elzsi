
import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { PettyCashApi } from '../petty-cash.api';
import { PettyCashLedgerDto } from '../petty-cash.models';

type Panel = 'fund' | 'expense' | 'replenish' | 'decide' | null;

@Component({
  selector: 'app-petty-cash-ledger-page',
  imports: [RouterLink, DatePipe, CurrencyPipe],
  templateUrl: './petty-cash-ledger-page.html',
})
export class PettyCashLedgerPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(PettyCashApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly ledger = signal<PettyCashLedgerDto | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly panel = signal<Panel>(null);
  readonly decideTxId = signal(0);

  // Form fields
  readonly fDate = signal(todayIst());
  readonly fAmount = signal<number | null>(null);
  readonly fDesc = signal('');
  readonly fRef = signal('');
  readonly fVoucher = signal('');
  readonly fApprove = signal(true);
  readonly fNote = signal('');

  readonly canManage = computed(() => this.auth.hasPermission('pettycash.manage'));
  readonly canWrite = computed(() => this.auth.hasPermission('pettycash.write'));
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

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
      this.ledger.set(await firstValueFrom(this.api.ledger(id)));
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    try {
      this.ledger.set(await firstValueFrom(this.api.ledger(this.id)));
    } catch (e) {
      this.error.set(messageFrom(e));
    }
  }

  private val(e: Event) {
    return (e.target as HTMLInputElement | HTMLSelectElement | HTMLTextAreaElement).value;
  }

  onDate(e: Event) {
    this.fDate.set(this.val(e));
  }

  onAmount(e: Event) {
    const v = this.val(e);
    this.fAmount.set(v === '' ? null : +v);
  }

  onDesc(e: Event) {
    this.fDesc.set(this.val(e));
  }

  onRef(e: Event) {
    this.fRef.set(this.val(e));
  }

  onVoucher(e: Event) {
    this.fVoucher.set(this.val(e));
  }

  onNote(e: Event) {
    this.fNote.set(this.val(e));
  }

  openPanel(p: Panel, txId = 0): void {
    this.panel.set(p);
    this.decideTxId.set(txId);

    this.fDate.set(todayIst());
    this.fAmount.set(null);
    this.fDesc.set('');
    this.fRef.set('');
    this.fVoucher.set('');
    this.fApprove.set(true);
    this.fNote.set('');
  }

  private validate(): string | null {
    if (!this.fDate()) return 'Date is required.';

    const p = this.panel();

    if (p !== 'decide') {
      if (!this.fAmount() || this.fAmount()! <= 0) {
        return 'Enter an amount greater than zero.';
      }

      if (!this.fDesc().trim()) {
        return 'Description is required.';
      }
    }

    return null;
  }

  async submit(): Promise<void> {
    const err = this.validate();

    if (err) {
      this.toast.error(err);
      return;
    }

    if (this.busy()) return;

    this.busy.set(true);

    try {
      const p = this.panel();

      if (p === 'fund') {
        await firstValueFrom(
          this.api.fund(this.id, {
            transactionDate: this.fDate(),
            amount: this.fAmount()!,
            description: this.fDesc().trim(),
            referenceNumber: this.fRef().trim() || null
          })
        );
      } else if (p === 'expense') {
        await firstValueFrom(
          this.api.expense(this.id, {
            transactionDate: this.fDate(),
            amount: this.fAmount()!,
            description: this.fDesc().trim(),
            referenceNumber: this.fRef().trim() || null,
            voucherNumber: this.fVoucher().trim() || null
          })
        );
      } else if (p === 'replenish') {
        await firstValueFrom(
          this.api.replenish(this.id, {
            transactionDate: this.fDate(),
            amount: this.fAmount()!,
            description: this.fDesc().trim()
          })
        );
      } else if (p === 'decide') {
        if (!this.fApprove() && !this.fNote().trim()) {
          this.toast.error('Give a reason when rejecting.');
          return;
        }

        await firstValueFrom(
          this.api.decide(this.decideTxId(), {
            approve: this.fApprove(),
            note: this.fNote().trim() || null
          })
        );
      }

      this.toast.success('Saved.');
      this.panel.set(null);
      await this.refresh();
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }
}
