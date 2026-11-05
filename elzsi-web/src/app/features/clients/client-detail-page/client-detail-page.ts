import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { firstValueFrom } from 'rxjs';
import { ClientsApi, ClientDto } from '../clients.api';
import { ToastService } from '../../../core/services/toast.service';
import { messageFrom } from '../../../core/services/error-message';

@Component({
  selector: 'app-client-detail-page',
  imports: [RouterLink],
  templateUrl: './client-detail-page.html',
})
export class ClientDetailPage {
  private readonly route  = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api    = inject(ClientsApi);
  private readonly toast  = inject(ToastService);

  readonly client  = signal<ClientDto | null>(null);
  readonly loading = signal(true);
  readonly busy    = signal(false);
  readonly error   = signal('');

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe(p => {
      void this.load(+(p.get('id') ?? 0));
    });
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true); this.error.set('');
    try { this.client.set(await firstValueFrom(this.api.get(id))); }
    catch (e) { this.error.set(messageFrom(e)); }
    finally { this.loading.set(false); }
  }

  async toggleActive(): Promise<void> {
    const c = this.client(); if (!c || this.busy()) return;
    const msg = c.isActive
      ? `Switch off ${c.name}? Managers will no longer be able to select this client for new projects.`
      : `Switch on ${c.name}?`;
    if (!confirm(msg)) return;
    this.busy.set(true);
    try {
      c.isActive ? await firstValueFrom(this.api.deactivate(c.id))
                 : await firstValueFrom(this.api.activate(c.id));
      this.toast.success(c.isActive ? 'Client switched off.' : 'Client switched on.');
      await this.load(c.id);
    } catch (e) { this.toast.error(messageFrom(e)); }
    finally { this.busy.set(false); }
  }
}