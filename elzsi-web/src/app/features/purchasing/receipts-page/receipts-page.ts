import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ISO_DATE } from '../../../core/services/date-utils';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { ToastService } from '../../../core/services/toast.service';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { PurchasingApi } from '../purchasing.api';
import { RECEIPT_STATUSES } from '../purchasing.constants';
import { ReceiptDto, ReceiptStatus } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';
import { PurchasingTabs } from '../purchasing-tabs/purchasing-tabs';

interface Q { page: number; search: string; projectId: number | null; status: ReceiptStatus | ''; from: string; to: string; sort: string; }

@Component({
  selector: 'app-receipts-page',
  imports: [RouterLink, DatePipe, Pager, PurchasingBadge, PurchasingTabs],
  templateUrl: './receipts-page.html',
})
export class ReceiptsPage {
  private readonly api = inject(PurchasingApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly statuses = RECEIPT_STATUSES;
  readonly sortOptions = [
    { value: '', text: 'Date, newest' },
    { value: 'date:asc', text: 'Date, oldest' },
    { value: 'number:desc', text: 'Number, high to low' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
  ];

  readonly list = new ListState<ReceiptDto, Q>({
    initial: { page: 1, search: '', projectId: null, status: '', from: '', to: '', sort: '' },
    parse: (p) => ({
      page: intParam(p, 'page') ?? 1,
      search: textParam(p, 'search'),
      projectId: intParam(p, 'projectId'),
      status: RECEIPT_STATUSES.includes(p.get('status') as ReceiptStatus) ? (p.get('status') as ReceiptStatus) : '',
      from: ISO_DATE.test(p.get('from') ?? '') ? (p.get('from') as string) : '',
      to: ISO_DATE.test(p.get('to') ?? '') ? (p.get('to') as string) : '',
      sort: this.sortOptions.some((o) => o.value === p.get('sort')) ? (p.get('sort') as string) : '',
    }),
    load: (q) => {
      const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
      return this.api.receipts({ page: q.page, pageSize: 20, search: q.search, projectId: q.projectId, status: q.status, from: q.from, to: q.to, sortBy, sortDir });
    },
  });

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly projects = signal<ProjectDto[]>([]);
  readonly hasFilters = computed(() => {
    const q = this.list.query();
    return !!q.search || !!q.projectId || !!q.status || !!q.from || !!q.to;
  });

  constructor() {
    void this.loadProjects();
  }

  private async loadProjects(): Promise<void> {
    try { this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items); } catch { /* the filter stays empty */ }
  }

  onFrom(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.list.query();
    if (input.value && q.to && input.value > q.to) { this.toast.error('The from date cannot be after the to date.'); input.value = q.from; return; }
    this.list.navigate({ from: input.value || null, page: null });
  }

  onTo(e: Event): void {
    const input = e.target as HTMLInputElement;
    const q = this.list.query();
    if (input.value && q.from && input.value < q.from) { this.toast.error('The to date cannot be before the from date.'); input.value = q.to; return; }
    this.list.navigate({ to: input.value || null, page: null });
  }
}