import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { ListState, intParam, textParam } from '../../../core/services/list-state';
import { Pager } from '../../../shared/components/pager/pager';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { PurchasingApi } from '../purchasing.api';
import { BADGE, ORDER_STATUSES } from '../purchasing.constants';
import { OrderDto, OrderStatus } from '../purchasing.models';
import { PurchasingBadge } from '../purchasing-badge/purchasing-badge';
import { PurchasingTabs } from '../purchasing-tabs/purchasing-tabs';

interface Q { page: number; search: string; projectId: number | null; status: OrderStatus | ''; overdue: boolean; sort: string; }

@Component({
  selector: 'app-orders-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, Pager, PurchasingBadge, PurchasingTabs],
  templateUrl: './orders-page.html',
})
export class OrdersPage {
  // Declared before `list`: the list starts loading as soon as it is created.
  private readonly api = inject(PurchasingApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);

  readonly statuses = ORDER_STATUSES;
  readonly statusLabel = (s: OrderStatus) => BADGE.order[s].label;
  readonly sortOptions = [
    { value: '', text: 'Newest first' },
    { value: 'expected:asc', text: 'Expected soonest' },
    { value: 'number:desc', text: 'Number, high to low' },
    { value: 'supplier:asc', text: 'Supplier A to Z' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
  ];

  readonly list = new ListState<OrderDto, Q>({
    initial: { page: 1, search: '', projectId: null, status: '', overdue: false, sort: '' },
    parse: (p) => ({
      page: intParam(p, 'page') ?? 1,
      search: textParam(p, 'search'),
      projectId: intParam(p, 'projectId'),
      status: ORDER_STATUSES.includes(p.get('status') as OrderStatus) ? (p.get('status') as OrderStatus) : '',
      overdue: p.get('overdue') === 'true',
      sort: this.sortOptions.some((o) => o.value === p.get('sort')) ? (p.get('sort') as string) : '',
    }),
    load: (q) => {
      const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
      return this.api.orders({ page: q.page, pageSize: 20, search: q.search, projectId: q.projectId, status: q.status, overdue: q.overdue || undefined, sortBy, sortDir });
    },
  });

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canManage = computed(() => this.auth.hasPermission('purchasing.manage'));
  readonly projects = signal<ProjectDto[]>([]);
  readonly hasFilters = computed(() => {
    const q = this.list.query();
    return !!q.search || !!q.projectId || !!q.status || q.overdue;
  });

  constructor() {
    void this.loadProjects();
  }

  private async loadProjects(): Promise<void> {
    try { this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items); } catch { /* the filter stays empty */ }
  }
}