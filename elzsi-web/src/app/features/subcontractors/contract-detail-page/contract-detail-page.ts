import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { maxDecimals } from '../../../shared/validators/money.validator';
import { ContractBadge } from '../contract-badge/contract-badge';
import { STATUS_BUTTON } from '../subcontractor.constants';
import { ContractDto, ContractStatus, VariationDto } from '../subcontractor.models';
import { ContractsApi } from '../subcontractors.api';

const notZero = (c: AbstractControl): ValidationErrors | null => (Number(c.value) === 0 ? { zero: true } : null);

@Component({
  selector: 'app-contract-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, ReactiveFormsModule, ConfirmDialog, ProgressBar, ContractBadge],
  templateUrl: './contract-detail-page.html',
  styleUrl: './contract-detail-page.scss',
})
export class ContractDetailPage {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ContractsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly contract = signal<ContractDto | null>(null);
  readonly variations = signal<VariationDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly progress = signal(0);
  readonly deciding = signal<{ v: VariationDto; approve: boolean } | null>(null);
  readonly note = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly button = (s: ContractStatus) => STATUS_BUTTON[s];

  readonly proposeForm = this.fb.group({
    description: ['', [Validators.required, Validators.maxLength(1000)]],
    amount: [null as number | null, [Validators.required, notZero, maxDecimals(2)]],
  });

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.deciding.set(null);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Contract not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      await this.refresh();
    } catch (e) {
      this.contract.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const [c, v] = await Promise.all([firstValueFrom(this.api.get(this.id)), firstValueFrom(this.api.variations(this.id))]);
    this.contract.set(c);
    this.variations.set(v);
    this.progress.set(c.completionPercent);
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

  // ---- status ----
  async changeStatus(next: ContractStatus): Promise<void> {
    const c = this.contract();
    if (!c || this.busy()) return;

    const messages: Record<ContractStatus, string> = {
      Draft: '',
      Active: 'Work can start. The original value, dates and scope can no longer be edited, only changed through variations.',
      Completed: 'The contract is finished. This cannot be undone.',
      Terminated: 'The contract is ended early. This cannot be undone.',
    };
    const ok = await this.dialog().ask({
      title: `${STATUS_BUTTON[next]}?`,
      message: messages[next],
      confirmLabel: STATUS_BUTTON[next],
      danger: next === 'Terminated',
    });
    if (!ok) return;

    await this.run(async () => {
      await firstValueFrom(this.api.changeStatus(c.id, next));
      this.toast.success(`Contract is now ${next}.`);
    });
  }

  // ---- completion ----
  onProgress(e: Event): void {
    this.progress.set(Number((e.target as HTMLInputElement).value));
  }

  async saveProgress(): Promise<void> {
    const c = this.contract();
    const value = this.progress();
    if (!c || this.busy()) return;
    if (!Number.isFinite(value) || value < 0 || value > 100) {
      this.toast.error('Enter a number from 0 to 100.');
      return;
    }
    await this.run(async () => {
      await firstValueFrom(this.api.progress(c.id, value, c.rowVersion));
      this.toast.success('Completion updated.');
    });
  }

  // ---- variations ----
  async propose(): Promise<void> {
    const c = this.contract();
    this.proposeForm.markAllAsTouched();
    if (!c || this.proposeForm.invalid || this.busy()) return;

    const v = this.proposeForm.getRawValue();
    await this.run(async () => {
      await firstValueFrom(this.api.propose(c.id, v.description.trim(), Number(v.amount)));
      this.proposeForm.reset({ description: '', amount: null });
      this.toast.success('Variation sent for approval.');
    });
  }

  startDecision(v: VariationDto, approve: boolean): void {
    this.deciding.set({ v, approve });
    this.note.set('');
  }

  onNote(e: Event): void {
    this.note.set((e.target as HTMLTextAreaElement).value);
  }

  async confirmDecision(): Promise<void> {
    const d = this.deciding();
    const c = this.contract();
    if (!d || !c || this.busy()) return;

    const note = this.note().trim();
    if (!d.approve && !note) {
      this.toast.error('Give a reason for rejecting this variation.');
      return;
    }

    await this.run(async () => {
      if (d.approve) await firstValueFrom(this.api.approve(c.id, d.v.id, note || null));
      else await firstValueFrom(this.api.reject(c.id, d.v.id, note));
      this.deciding.set(null);
      this.toast.success(d.approve ? 'Variation approved.' : 'Variation rejected.');
    });
  }

  fieldError(name: 'description' | 'amount'): string | null {
    const c = this.proposeForm.controls[name];
    if (!(c.touched && c.invalid)) return null;
    if (c.hasError('required')) return name === 'amount' ? 'Enter the amount.' : 'Describe the change.';
    if (c.hasError('zero')) return 'The amount cannot be zero.';
    if (c.hasError('maxDecimals')) return 'Use at most 2 decimal places.';
    if (c.hasError('maxlength')) return 'This is too long.';
    return 'This is not valid.';
  }
}