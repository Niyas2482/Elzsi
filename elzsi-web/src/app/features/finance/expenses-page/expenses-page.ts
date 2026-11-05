import { CurrencyPipe, DatePipe } from '@angular/common';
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
import { FinanceApi } from '../finance.api';
import { EXPENSE_STATUSES, STATUS_META } from '../finance.constants';
import { ExpenseCategoryDto, ExpenseDto, ExpenseStatus, MyApprovalDto } from '../finance.models';
import { FinanceBadge } from '../finance-badge/finance-badge';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

interface Q {
  page: number; search: string; projectId: number | null; categoryId: number | null; status: ExpenseStatus | '';
  mine: boolean; awaiting: boolean; from: string; to: string; sort: string;
}

@Component({
  selector: 'app-expenses-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, Pager, FinanceBadge, FinanceTabs],
  templateUrl: './expenses-page.html',
})
export class ExpensesPage {
  // Declared before `list`: the list starts loading as soon as it is created.
  private readonly api = inject(FinanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly statuses = EXPENSE_STATUSES;
  readonly statusLabel = (s: ExpenseStatus) => STATUS_META[s].label;
  readonly sortOptions = [
    { value: '', text: 'Date, newest' },
    { value: 'date:asc', text: 'Date, oldest' },
    { value: 'amount:desc', text: 'Amount, high to low' },
    { value: 'number:desc', text: 'Number, high to low' },
    { value: 'project:asc', text: 'Project' },
    { value: 'status:asc', text: 'Status' },
  ];

  readonly list = new ListState<ExpenseDto, Q>({
    initial: { page: 1, search: '', projectId: null, categoryId: null, status: '', mine: false, awaiting: false, from: '', to: '', sort: '' },
    parse: (p) => ({
      page: intParam(p, 'page') ?? 1,
      search: textParam(p, 'search'),
      projectId: intParam(p, 'projectId'),
      categoryId: intParam(p, 'categoryId'),
      status: EXPENSE_STATUSES.includes(p.get('status') as ExpenseStatus) ? (p.get('status') as ExpenseStatus) : '',
      mine: p.get('mine') === 'true',
      awaiting: p.get('awaitingMe') === 'true',
      from: ISO_DATE.test(p.get('from') ?? '') ? (p.get('from') as string) : '',
      to: ISO_DATE.test(p.get('to') ?? '') ? (p.get('to') as string) : '',
      sort: this.sortOptions.some((o) => o.value === p.get('sort')) ? (p.get('sort') as string) : '',
    }),
    load: (q) => {
      const [sortBy, sortDir] = q.sort ? q.sort.split(':') : ['', ''];
      return this.api.expenses({
        page: q.page, pageSize: 20, search: q.search, projectId: q.projectId, categoryId: q.categoryId, status: q.status,
        mine: q.mine || undefined, awaitingMe: q.awaiting || undefined, from: q.from, to: q.to, sortBy, sortDir,
      });
    },
  });

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canCreate = computed(() => this.auth.hasPermission('finance.request'));
  readonly canApprove = computed(() => this.auth.hasPermission('finance.approve'));
  readonly projects = signal<ProjectDto[]>([]);
  readonly categories = signal<ExpenseCategoryDto[]>([]);
  readonly mine = signal<MyApprovalDto | null>(null);
  readonly waiting = signal<number | null>(null);

  readonly hasFilters = computed(() => {
    const q = this.list.query();
    return !!q.search || !!q.projectId || !!q.categoryId || !!q.status || q.mine || q.awaiting || !!q.from || !!q.to;
  });

  constructor() {
    void this.loadSide();
  }

  // The filters, the approval limit and the waiting count. A failure here must not break the page.
  private async loadSide(): Promise<void> {
    try { this.projects.set((await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items); } catch { /* the filter stays empty */ }
    try { this.categories.set(await firstValueFrom(this.api.categories(true))); } catch { /* the filter stays empty */ }
    try { this.mine.set(await firstValueFrom(this.api.myApproval())); } catch { /* no banner */ }
    if (this.canApprove()) {
      try { this.waiting.set((await firstValueFrom(this.api.expenses({ awaitingMe: true, pageSize: 1 }))).totalCount); } catch { /* no count */ }
    }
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

  showWaiting(): void { this.list.navigate({ awaitingMe: 'true', page: null }); }
}