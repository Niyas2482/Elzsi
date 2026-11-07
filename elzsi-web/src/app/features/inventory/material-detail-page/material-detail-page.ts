
import { CurrencyPipe, DecimalPipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { InventoryApi } from '../inventory.api';
import { MaterialDetail } from '../inventory.models';

@Component({
  selector: 'app-material-detail-page',
  imports: [RouterLink, CurrencyPipe, DecimalPipe, ConfirmDialog],
  templateUrl: './material-detail-page.html',
  styleUrl: './material-detail-page.scss',
})
export class MaterialDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(InventoryApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly detail = signal<MaterialDetail | null>(null);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canMaster = computed(() => this.auth.hasPermission('inventory.master'));
  readonly canMove = computed(() => this.auth.hasPermission('inventory.write'));

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');

    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Material not found.');
      this.loading.set(false);
      return;
    }

    this.id = id;

    try {
      this.detail.set(await firstValueFrom(this.api.material(id)));
    } catch (e) {
      this.detail.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  async toggleActive(): Promise<void> {
    const d = this.detail();
    if (!d || this.busy()) return;

    const m = d.material;

    const ok = await this.dialog().ask({
      title: m.isActive ? 'Switch this material off?' : 'Switch this material on?',
      message: m.isActive
        ? 'It cannot be chosen for new movements. This only works when no stock is left. History is kept.'
        : 'It can be chosen for new movements again.',
      confirmLabel: m.isActive ? 'Switch off' : 'Switch on',
      danger: m.isActive,
    });

    if (!ok) return;

    this.busy.set(true);

    try {
      await firstValueFrom(
        m.isActive
          ? this.api.deactivateMaterial(m.id)
          : this.api.activateMaterial(m.id)
      );

      this.toast.success(m.isActive ? 'Material switched off.' : 'Material switched on.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      try {
        this.detail.set(await firstValueFrom(this.api.material(this.id)));
      } catch {
        // The page keeps the existing detail if refreshing fails.
      }

      this.busy.set(false);
    }
  }
}
