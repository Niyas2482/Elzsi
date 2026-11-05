import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { ContractBadge } from '../contract-badge/contract-badge';
import { ContractDto, SubcontractorDto } from '../subcontractor.models';
import { ContractsApi, SubcontractorsApi } from '../subcontractors.api';

@Component({
  selector: 'app-subcontractor-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, ConfirmDialog, ProgressBar, ContractBadge],
  templateUrl: './subcontractor-detail-page.html',
  styleUrl: './subcontractor-detail-page.scss',
})
export class SubcontractorDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(SubcontractorsApi);
  private readonly contractsApi = inject(ContractsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly sub = signal<SubcontractorDto | null>(null);
  readonly contracts = signal<ContractDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canWrite = computed(() => this.auth.hasPermission('subcontractors.write'));
  readonly canAddContract = computed(() => this.auth.hasPermission('contracts.write') && (this.sub()?.isActive ?? false));

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Subcontractor not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      await this.refresh();
    } catch (e) {
      this.sub.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const [s, c] = await Promise.all([
      firstValueFrom(this.api.get(this.id)),
      firstValueFrom(this.contractsApi.list({ subcontractorId: this.id, pageSize: 100, sortBy: 'enddate', sortDir: 'desc' })),
    ]);
    this.sub.set(s);
    this.contracts.set(c.items);
  }

  async toggleActive(): Promise<void> {
    const s = this.sub();
    if (!s || this.busy()) return;

    const ok = await this.dialog().ask({
      title: s.isActive ? 'Switch this company off?' : 'Switch this company on?',
      message: s.isActive
        ? 'It cannot be chosen for new contracts. Its history is kept.'
        : 'It can be chosen for new contracts again.',
      confirmLabel: s.isActive ? 'Switch off' : 'Switch on',
      danger: s.isActive,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(s.isActive ? this.api.deactivate(s.id) : this.api.activate(s.id));
      this.toast.success(s.isActive ? 'Company switched off.' : 'Company switched on.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      try { await this.refresh(); } catch { /* the page keeps what it has */ }
      this.busy.set(false);
    }
  }
}