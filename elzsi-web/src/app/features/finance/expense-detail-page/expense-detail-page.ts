import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { FinanceApi } from '../finance.api';
import { MODE_LABEL } from '../finance.constants';
import { ExpenseDto } from '../finance.models';
import { FinanceBadge } from '../finance-badge/finance-badge';

type Panel = 'approve' | 'reject' | 'cancel' | null;

@Component({
  selector: 'app-expense-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, ConfirmDialog, FinanceBadge],
  templateUrl: './expense-detail-page.html',
})
export class ExpenseDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(FinanceApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly expense = signal<ExpenseDto | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly panel = signal<Panel>(null);
  readonly note = signal('');
  readonly override = signal(false);

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly modeLabel = (m: ExpenseDto['paymentMode']) => MODE_LABEL[m];

  // What the budget would look like after this expense is approved.
  readonly after = computed(() => {
    const e = this.expense();
    return e && e.categoryRemaining !== null ? e.categoryRemaining - e.amount : null;
  });

  // An approver can approve now when the server would accept it: inside the budget, or an admin overriding it.
  readonly approveBlocked = computed(() => {
    const e = this.expense();
    if (!e || !e.canDecide) return '';
    if (!e.wouldExceedBudget || e.canOverride) return '';
    return e.hasBudget
      ? 'This would take the category over budget. Only an admin can approve it with an override.'
      : 'No budget is set for this category on this project. Only an admin can approve it with an override.';
  });

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.panel.set(null);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Expense not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;
    try {
      this.expense.set(await firstValueFrom(this.api.expense(id)));
    } catch (e) {
      this.expense.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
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
      try { this.expense.set(await firstValueFrom(this.api.expense(this.id))); } catch (e) { this.error.set(messageFrom(e)); }
      this.busy.set(false);
    }
  }

  async submit(): Promise<void> {
    const e = this.expense();
    if (!e || this.busy()) return;
    const ok = await this.dialog().ask({ title: 'Submit this expense?', message: 'It goes to an approver. You cannot edit it unless it is rejected.', confirmLabel: 'Submit' });
    if (!ok) return;
    await this.run(async () => { await firstValueFrom(this.api.submitExpense(e.id)); this.toast.success('Expense submitted for approval.'); });
  }

  async reopen(): Promise<void> {
    const e = this.expense();
    if (!e || this.busy()) return;
    await this.run(async () => { await firstValueFrom(this.api.reopenExpense(e.id)); this.toast.success('The expense is a draft again. Fix it and submit it.'); });
  }

  async discard(): Promise<void> {
    const e = this.expense();
    if (!e || this.busy()) return;
    const ok = await this.dialog().ask({ title: 'Discard this draft?', message: 'The draft is deleted. A submitted expense can never be deleted.', confirmLabel: 'Discard draft', danger: true });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.discardExpense(e.id));
      this.toast.success('Draft discarded.');
      await this.router.navigate([this.base(), 'finance', 'expenses']);
    } catch (err) {
      this.toast.error(messageFrom(err));
    } finally {
      this.busy.set(false);
    }
  }

  startPanel(p: Panel): void { this.panel.set(p); this.note.set(''); this.override.set(false); }
  onNote(e: Event): void { this.note.set((e.target as HTMLTextAreaElement).value); }
  onOverride(e: Event): void { this.override.set((e.target as HTMLInputElement).checked); }

  async confirmPanel(): Promise<void> {
    const p = this.panel();
    const e = this.expense();
    const note = this.note().trim();
    if (!p || !e || this.busy()) return;

    if (p === 'reject' && !note) { this.toast.error('Say why the expense is rejected.'); return; }
    if (p === 'cancel' && note.length < 5) { this.toast.error('Give a reason of at least 5 characters.'); return; }
    if (p === 'approve' && e.wouldExceedBudget) {
      if (!this.override()) { this.toast.error('Tick "approve over budget" to confirm the override.'); return; }
      if (note.length < 5) { this.toast.error('A reason of at least 5 characters is required to override the budget.'); return; }
    }

    await this.run(async () => {
      if (p === 'approve') await firstValueFrom(this.api.approveExpense(e.id, note || null, e.wouldExceedBudget && this.override()));
      else if (p === 'reject') await firstValueFrom(this.api.rejectExpense(e.id, note));
      else await firstValueFrom(this.api.cancelExpense(e.id, note));
      this.panel.set(null);
      this.toast.success(p === 'approve' ? 'Expense approved.' : p === 'reject' ? 'Expense rejected.' : 'Expense cancelled.');
    });
  }
}