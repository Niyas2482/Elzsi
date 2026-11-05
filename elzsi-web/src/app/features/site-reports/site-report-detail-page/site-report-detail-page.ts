import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ACTION_LABEL } from '../site-report.constants';
import { SiteReportDto, SiteReportEventDto } from '../site-report.models';
import { SiteReportBadge } from '../site-report-badge/site-report-badge';
import { SiteReportsApi } from '../site-reports.api';

@Component({
  selector: 'app-site-report-detail-page',
  imports: [RouterLink, DatePipe, ConfirmDialog, SiteReportBadge],
  templateUrl: './site-report-detail-page.html',
  styleUrl: './site-report-detail-page.scss',
})
export class SiteReportDetailPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(SiteReportsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly report = signal<SiteReportDto | null>(null);
  readonly events = signal<SiteReportEventDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly reviewing = signal<'review' | 'return' | null>(null);
  readonly note = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly actionLabel = (a: SiteReportEventDto['action']) => ACTION_LABEL[a];

  private id = 0;

  constructor() {
    this.route.paramMap.pipe(takeUntilDestroyed()).subscribe((p) => void this.load(Number(p.get('id'))));
  }

  private async load(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    this.reviewing.set(null);
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Report not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      await this.refresh();
    } catch (e) {
      this.report.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async refresh(): Promise<void> {
    const [r, ev] = await Promise.all([firstValueFrom(this.api.get(this.id)), firstValueFrom(this.api.events(this.id))]);
    this.report.set(r);
    this.events.set(ev);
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

  async submit(): Promise<void> {
    const r = this.report();
    if (!r || this.busy()) return;
    const ok = await this.dialog().ask({
      title: 'Submit this report?',
      message: 'It goes to the reviewer. You cannot edit it unless it is returned.',
      confirmLabel: 'Submit',
    });
    if (!ok) return;
    await this.run(async () => {
      await firstValueFrom(this.api.submit(r.id));
      this.toast.success('Report submitted for review.');
    });
  }

  async discard(): Promise<void> {
    const r = this.report();
    if (!r || this.busy()) return;
    const ok = await this.dialog().ask({
      title: 'Discard this draft?',
      message: 'The draft is deleted. A submitted report can never be deleted.',
      confirmLabel: 'Discard draft',
      danger: true,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.discard(r.id));
      this.toast.success('Draft discarded.');
      await this.router.navigate([this.base(), 'site-reports']);
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  startReview(kind: 'review' | 'return'): void {
    this.reviewing.set(kind);
    this.note.set('');
  }

  onNote(e: Event): void {
    this.note.set((e.target as HTMLTextAreaElement).value);
  }

  async confirmReview(): Promise<void> {
    const r = this.report();
    const kind = this.reviewing();
    if (!r || !kind || this.busy()) return;

    const note = this.note().trim();
    if (kind === 'return' && !note) {
      this.toast.error('Say what needs to be fixed.');
      return;
    }

    await this.run(async () => {
      if (kind === 'review') await firstValueFrom(this.api.review(r.id, note || null));
      else await firstValueFrom(this.api.returnReport(r.id, note));
      this.reviewing.set(null);
      this.toast.success(kind === 'review' ? 'Report reviewed.' : 'Report returned to the author.');
    });
  }
}