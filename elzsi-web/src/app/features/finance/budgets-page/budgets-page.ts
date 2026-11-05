import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { intParam } from '../../../core/services/list-state';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProgressBar } from '../../../shared/components/progress-bar/progress-bar';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { FinanceApi } from '../finance.api';
import { MAX_AMOUNT, decimalsOk } from '../finance.constants';
import { BudgetCategoryDto, BudgetRevisionDto, BudgetSummaryDto } from '../finance.models';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

@Component({
  selector: 'app-budgets-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, ProgressBar, FinanceTabs],
  templateUrl: './budgets-page.html',
})
export class BudgetsPage {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(FinanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly projects = signal<ProjectDto[]>([]);
  readonly projectId = signal(0);
  readonly summary = signal<BudgetSummaryDto | null>(null);
  readonly revisions = signal<BudgetRevisionDto[]>([]);
  readonly showRevisions = signal(false);
  readonly loading = signal(false);
  readonly error = signal('');
  readonly busy = signal(false);

  readonly editing = signal<BudgetCategoryDto | null>(null);
  readonly amount = signal<number | null>(null);
  readonly reason = signal('');
  readonly panelError = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly capped = (p: number) => Math.max(0, Math.min(100, p));

  // What is wrong with the budget being typed. The same rules the API applies; the API has the last word.
  readonly editProblem = computed(() => {
    const row = this.editing();
    const s = this.summary();
    const a = this.amount();
    if (!row || !s) return '';
    if (a === null || Number.isNaN(a) || a < 0) return 'Enter the budget (0 or more).';
    if (!decimalsOk(a, 2)) return 'At most 2 decimal places.';
    if (a > MAX_AMOUNT) return 'The budget is too large.';
    if (!row.hasBudget && a <= 0) return 'Enter a budget above zero for a new category.';
    if (a < row.approved) return `The budget cannot be less than what is already approved (${row.approved}).`;
    const others = s.allocated - (row.hasBudget ? row.budget : 0);
    if (others + a > s.approvedBudget) return `The category budgets would add up to ${others + a}, more than the project's approved budget (${s.approvedBudget}).`;
    if (row.hasBudget && a === row.budget) return 'The budget is already that amount.';
    if (row.hasBudget && this.reason().trim().length < 5) return 'Give a reason of at least 5 characters for changing a budget.';
    return '';
  });

  constructor() {
    this.route.queryParamMap.pipe(takeUntilDestroyed()).subscribe((p) => {
      const id = intParam(p, 'projectId') ?? 0;
      this.projectId.set(id);
      this.editing.set(null);
      if (id) void this.loadSummary(id); else this.summary.set(null);
    });
    void this.loadProjects();
  }

  private async loadProjects(): Promise<void> {
    try {
      const items = (await firstValueFrom(this.projectsApi.list({ pageSize: 100 }))).items;
      this.projects.set(items);
      if (!this.projectId() && items.length > 0) {
        void this.router.navigate([], { relativeTo: this.route, queryParams: { projectId: items[0].id }, replaceUrl: true });
      }
    } catch (e) {
      this.error.set(messageFrom(e));
    }
  }

  private async loadSummary(id: number): Promise<void> {
    this.loading.set(true);
    this.error.set('');
    try {
      this.summary.set(await firstValueFrom(this.api.budget(id)));
      if (this.showRevisions()) await this.loadRevisions(id);
    } catch (e) {
      this.summary.set(null);
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  private async loadRevisions(id: number): Promise<void> {
    try { this.revisions.set(await firstValueFrom(this.api.revisions(id))); } catch { this.revisions.set([]); }
  }

  onProject(e: Event): void {
    const v = (e.target as HTMLSelectElement).value;
    void this.router.navigate([], { relativeTo: this.route, queryParams: { projectId: v || null } });
  }

  async toggleRevisions(): Promise<void> {
    const next = !this.showRevisions();
    this.showRevisions.set(next);
    if (next && this.projectId()) await this.loadRevisions(this.projectId());
  }

  startEdit(row: BudgetCategoryDto): void {
    this.editing.set(row);
    this.amount.set(row.hasBudget ? row.budget : null);
    this.reason.set('');
    this.panelError.set('');
  }

  onAmount(e: Event): void { const v = (e.target as HTMLInputElement).value; this.amount.set(v === '' ? null : Number(v)); }
  onReason(e: Event): void { this.reason.set((e.target as HTMLInputElement).value); }

  async saveBudget(): Promise<void> {
    const row = this.editing();
    if (!row || this.busy()) return;
    const problem = this.editProblem();
    if (problem) { this.panelError.set(problem); return; }

    this.busy.set(true);
    this.panelError.set('');
    try {
      const s = await firstValueFrom(this.api.setBudget(this.projectId(), row.categoryId, {
        amount: Number(this.amount()), reason: this.reason().trim() || null, rowVersion: row.rowVersion,
      }));
      this.summary.set(s);
      this.editing.set(null);
      this.toast.success(`Budget of ${row.categoryName} saved.`);
      if (this.showRevisions()) await this.loadRevisions(this.projectId());
    } catch (e) {
      this.panelError.set(messageFrom(e));
      await this.loadSummary(this.projectId());       // another person may have changed the budget
    } finally {
      this.busy.set(false);
    }
  }
}