import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { TradeDto } from '../trade.models';
import { TradesApi } from '../trades.api';

@Component({
  selector: 'app-trades-page',
  imports: [ReactiveFormsModule],
  templateUrl: './trades-page.html',
  styleUrl: './trades-page.scss',
})
export class TradesPage implements OnInit {
  private readonly api = inject(TradesApi);
  private readonly toast = inject(ToastService);

  readonly trades = signal<TradeDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly editingId = signal<number | null>(null);
  readonly formError = signal('');

  readonly newName = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] });
  readonly editName = new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(100)] });

  ngOnInit(): void {
    void this.load();
  }

  async load(): Promise<void> {
    this.error.set('');
    try {
      this.trades.set(await firstValueFrom(this.api.list(true)));
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  async add(): Promise<void> {
    if (this.busy()) return;
    this.formError.set('');
    this.newName.markAsTouched();
    if (this.newName.invalid) {
      this.formError.set('Enter a trade name (up to 100 characters).');
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.create(this.newName.value.trim()));
      this.newName.reset('');
      this.toast.success('Trade added.');
      await this.load();
    } catch (e) {
      this.formError.set(this.messageOf(e));
    } finally {
      this.busy.set(false);
    }
  }

  startEdit(t: TradeDto): void {
    this.editingId.set(t.id);
    this.editName.setValue(t.name);
  }

  cancelEdit(): void {
    this.editingId.set(null);
  }

  async saveEdit(t: TradeDto): Promise<void> {
    if (this.busy()) return;
    this.editName.markAsTouched();
    if (this.editName.invalid) {
      this.toast.error('Enter a trade name (up to 100 characters).');
      return;
    }

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.rename(t.id, this.editName.value.trim()));
      this.editingId.set(null);
      this.toast.success('Trade renamed.');
      await this.load();
    } catch (e) {
      this.toast.error(this.messageOf(e));
    } finally {
      this.busy.set(false);
    }
  }

  async toggle(t: TradeDto): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    try {
      await firstValueFrom(t.isActive ? this.api.deactivate(t.id) : this.api.activate(t.id));
      this.toast.success(t.isActive ? 'Trade switched off.' : 'Trade switched on.');
      await this.load();
    } catch (e) {
      this.toast.error(this.messageOf(e));
    } finally {
      this.busy.set(false);
    }
  }

  private messageOf(e: unknown): string {
    const err = e as HttpErrorResponse;
    const first = err?.error?.errors ? (Object.values(err.error.errors)[0] as string[] | undefined)?.[0] : null;
    return first ?? messageFrom(e);
  }
}