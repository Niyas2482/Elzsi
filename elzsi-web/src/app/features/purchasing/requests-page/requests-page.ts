import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { PurchasingApi } from '../purchasing.api';
import { BADGE, REQUEST_STATUSES } from '../purchasing.constants';
import { RequestDto, RequestStatus } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';
import { PurchasingTabs } from '../purchasing-tabs/purchasing-tabs';

interface Q { page: number; search: string; projectId: number | null; status: RequestStatus | ''; mine: boolean; sort: string; }

@Component({
  selector: 'app-requests-page',
  imports: [RouterLink, DatePipe, Pager, PurchasingBadge, PurchasingTabs],
  templateUrl: './requests-page.html',
})
export class RequestsPage {
  private readonly api = inject(PurchasingApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);

  readonly statuses = REQUEST_STATUSES;
  readonly statusLabel = (s: RequestStatus) => BADGE.request[s].label;
  readonly sortOptions = [
    { value: '', text: 'Newest first' },
    { value: 'required:asc', text: 'Required soonest' },
    { value: 'number:desc', text: 'Number, high to low' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
  ];

  readonly list = new ListState<RequestDto, Q>({
    initial: { page: 1, search: '', projectId: null, status: '', mine: false, sort: '' },
    parse: (p) => ({
      page: intParam(p, 'page') ?? 1,
      search: textParam(p, 'search'),
      projectId: intParam(p, 'projectId'),
      status: REQUEST_STATUSES.includes(p.get('status') as RequestStatus) ? (p.get('status') as RequestStatus) : '',
      mine: p.get('mine') === 'true',
      sort: this.sortOptions.some((o) => o.value === p.get('sort')) ? (p.get('sort') as string) : '',
    }),
    load: (q) => {
      const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
      return this.api.requests({ page: q.page, pageSize: 20, search: q.search, projectId: q.projectId, status: q.status, mine: q.mine || undefined, sortBy, sortDir });
    },
  });

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('purchasing.request'));
  readonly projects = signal<ProjectDto[]>([]);
  readonly hasFilters = computed(() => {
    const q = this.list.query();
    return !!q.search || !!q.projectId || !!q.status || q.mine;
  });

  constructor() {
    void this.loadProjects();
  }

  private async loadProjects(): Promise<void> {
    try { this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items); } catch { /* the filter stays empty */ }
  }
}