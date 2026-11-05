import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ManagerDto, ManagersApi } from '../managers.api';

@Component({
  selector: 'app-manager-detail-page',
  imports: [RouterLink, DatePipe],
  templateUrl: './manager-detail-page.html',
})
export class ManagerDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly api   = inject(ManagersApi);
  private readonly auth  = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly manager   = signal<ManagerDto | null>(null);
  readonly loading   = signal(true);
  readonly error     = signal('');
  readonly busy      = signal(false);
  readonly canManage = computed(() => this.auth.hasPermission('users.manage'));
  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(p => void this.load(+(p.get('id') ?? 0)));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true); this.error.set(''); this.id = id;
    try { this.manager.set(await firstValueFrom(this.api.get(id))); }
    catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  async toggleActive(): Promise<void> {
    const m = this.manager(); if (!m || this.busy()) return;
    if (m.isActive && !confirm(`Deactivate ${m.fullName}?\nThey will not be able to log in until reactivated.`)) return;
    this.busy.set(true);
    try {
      m.isActive ? await firstValueFrom(this.api.deactivate(m.id)) : await firstValueFrom(this.api.activate(m.id));
      this.toast.success(`${m.fullName} ${m.isActive ? 'deactivated' : 'activated'}.`);
      await this.load(this.id);
    } catch (e) { this.toast.error(messageFrom(e)); }
    finally { this.busy.set(false); }
  }
}