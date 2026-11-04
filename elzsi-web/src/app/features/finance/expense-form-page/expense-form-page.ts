import { HttpErrorResponse } from '@angular/common/http';
import { CurrencyPipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { HasUnsavedChanges } from '../../../core/guards/unsaved-changes.guard';
import { addDays, todayIst } from '../../../core/services/date-utils';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ProjectDto } from '../../projects/project.models';
import { ProjectsApi } from '../../projects/projects.api';
import { FinanceApi } from '../finance.api';
import { MAX_AMOUNT, PAYMENT_MODES, WINDOW_DAYS, clean, decimalsOk } from '../finance.constants';
import { BudgetSummaryDto, ExpenseCategoryDto, ExpenseDto, PaymentMode } from '../finance.models';

@Component({
  selector: 'app-expense-form-page',
  imports: [RouterLink, CurrencyPipe],
  templateUrl: './expense-form-page.html',
})
export class ExpenseFormPage implements OnInit, HasUnsavedChanges {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly api = inject(FinanceApi);
  private readonly projectsApi = inject(ProjectsApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);

  readonly today = todayIst();
  readonly modes = PAYMENT_MODES;
  readonly categories = signal<ExpenseCategoryDto[]>([]);
  readonly projects = signal<ProjectDto[]>([]);
  readonly expense = signal<ExpenseDto | null>(null);
  readonly budget = signal<BudgetSummaryDto | null>(null);

  readonly projectId = signal(0);
  readonly categoryId = signal(0);
  readonly date = signal(todayIst());
  readonly amount = signal<number | null>(null);
  readonly description = signal('');
  readonly vendor = signal('');
  readonly mode = signal<PaymentMode>('Cash');
  readonly reference = signal('');

  readonly loading = signal(true);
  readonly loadFailed = signal(false);
  readonly saving = signal(false);
  readonly submitted = signal(false);
  readonly dirty = signal(false);
  readonly banner = signal('');
  readonly conflict = signal(false);

  readonly isEdit = computed(() => this.expense() !== null);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly backLink = computed(() => (this.isEdit() ? [this.base(), 'finance', 'expenses', this.expense()!.id] : [this.base(), 'finance', 'expenses']));
  readonly minDate = computed(() => (this.auth.hasPermission('finance.manage') ? null : addDays(this.today, -WINDOW_DAYS)));

  // Categories to choose from: the active ones, plus the current one when editing.
  readonly categoryOptions = computed(() => this.categories().filter((c) => c.isActive || c.id === this.expense()?.categoryId));

  // Everything that is wrong right now. The same rules the API applies; the API has the last word.
  readonly problems = computed(() => {
    const p: Record<string, string> = {};
    if (!this.isEdit() && !this.projectId()) p['project'] = 'Select a project.';
    if (!this.categoryId()) p['category'] = 'Choose a category.';

    const d = this.date();
    if (!d) p['date'] = 'Expense date is required.';
    else if (d > this.today) p['date'] = 'An expense cannot be dated in the future.';
    else if (this.minDate() && d < (this.minDate() as string)) p['date'] = `Only an admin can enter expenses older than ${WINDOW_DAYS} days.`;

    const a = this.amount();
    if (a === null || !(a > 0)) p['amount'] = 'The amount must be more than zero.';
    else if (!decimalsOk(a, 2)) p['amount'] = 'The amount can have at most 2 decimal places.';
    else if (a > MAX_AMOUNT) p['amount'] = 'The amount is too large.';

    if (!this.description().trim()) p['description'] = 'Describe the expense.';
    return p;
  });
  readonly hasProblems = computed(() => Object.keys(this.problems()).length > 0);

  // The budget of the chosen category on the chosen project, so the person knows before submitting.
  readonly budgetHint = computed(() => {
    const b = this.budget();
    const cid = this.categoryId();
    if (!b || !cid) return null;
    const row = b.categories.find((c) => c.categoryId === cid);
    if (!row || !row.hasBudget) {
      return { kind: 'none' as const, budget: 0, remaining: 0, text: `No budget is set for this category on ${b.projectCode}. An admin must set one before this expense can be approved.` };
    }
    const over = (this.amount() ?? 0) > row.remaining;
    return { kind: over ? ('over' as const) : ('ok' as const), budget: row.budget, remaining: row.remaining, text: '' };
  });

  async ngOnInit(): Promise<void> {
    try {
      const idParam = this.route.snapshot.paramMap.get('id');
      const [categories, projects] = await Promise.all([
        firstValueFrom(this.api.categories(true)),
        firstValueFrom(this.projectsApi.list({ pageSize: 100 })),
      ]);
      this.categories.set(categories);
      this.projects.set(projects.items.filter((p) => p.status !== 'Completed'));

      if (idParam !== null) {
        const id = Number(idParam);
        if (!Number.isInteger(id) || id < 1) throw { status: 404, error: { detail: 'Expense not found.' } };
        const e = await firstValueFrom(this.api.expense(id));
        this.fill(e);
        void this.loadBudget(e.projectId);
      } else if (this.projects().length === 1) {
        this.projectId.set(this.projects()[0].id);
        void this.loadBudget(this.projectId());
      }
      this.dirty.set(false);
    } catch (e) {
      this.banner.set(messageFrom(e));
      this.loadFailed.set(true);
    } finally {
      this.loading.set(false);
    }
  }

  private async loadBudget(projectId: number): Promise<void> {
    if (!projectId) { this.budget.set(null); return; }
    try { this.budget.set(await firstValueFrom(this.api.budget(projectId))); } catch { this.budget.set(null); }
  }

  private fill(e: ExpenseDto): void {
    this.expense.set(e);
    this.projectId.set(e.projectId);
    this.categoryId.set(e.categoryId);
    this.date.set(e.expenseDate);
    this.amount.set(e.amount);
    this.description.set(e.description);
    this.vendor.set(e.vendor ?? '');
    this.mode.set(e.paymentMode);
    this.reference.set(e.referenceNumber ?? '');
    this.dirty.set(false);
  }

  // ---- editing ----
  private touch(): void { this.dirty.set(true); }
  private value(e: Event): string { return (e.target as HTMLInputElement).value; }

  onProject(e: Event): void { const id = Number(this.value(e)); this.projectId.set(id); void this.loadBudget(id); this.touch(); }
  onCategory(e: Event): void { this.categoryId.set(Number(this.value(e))); this.touch(); }
  onDate(e: Event): void { this.date.set(this.value(e)); this.touch(); }
  onAmount(e: Event): void { const v = this.value(e); this.amount.set(v === '' ? null : Number(v)); this.touch(); }
  onDescription(e: Event): void { this.description.set(this.value(e)); this.touch(); }
  onVendor(e: Event): void { this.vendor.set(this.value(e)); this.touch(); }
  onMode(e: Event): void { this.mode.set(this.value(e) as PaymentMode); this.touch(); }
  onReference(e: Event): void { this.reference.set(this.value(e)); this.touch(); }

  shown(name: string): boolean { return this.submitted() && !!this.problems()[name]; }

  hasUnsavedChanges(): boolean {
    return this.dirty() && !this.saving();
  }

  async save(submitAfter: boolean): Promise<void> {
    if (this.saving()) return;                       // stops double submits
    this.submitted.set(true);
    this.banner.set('');
    this.conflict.set(false);
    if (this.hasProblems()) { this.banner.set('Please fix the highlighted fields.'); return; }

    const body = {
      categoryId: this.categoryId(), expenseDate: this.date(), amount: Number(this.amount()),
      description: this.description().trim(), vendor: clean(this.vendor()), paymentMode: this.mode(), referenceNumber: clean(this.reference()),
    };

    this.saving.set(true);
    try {
      let saved = this.isEdit()
        ? await firstValueFrom(this.api.updateExpense(this.expense()!.id, { ...body, rowVersion: this.expense()!.rowVersion }))
        : await firstValueFrom(this.api.createExpense({ ...body, projectId: this.projectId() }));
      this.dirty.set(false);

      if (submitAfter) {
        try {
          saved = await firstValueFrom(this.api.submitExpense(saved.id));
          this.toast.success('Expense submitted for approval.');
        } catch (e) {
          this.toast.error(`Saved, but it could not be submitted: ${messageFrom(e)}`);
        }
      } else {
        this.toast.success(this.isEdit() ? 'Expense updated.' : 'Draft saved.');
      }
      await this.router.navigate([this.base(), 'finance', 'expenses', saved.id]);
    } catch (e) {
      const he = e as HttpErrorResponse;
      if (he?.status === 409 && he.error?.code === 'concurrency_conflict') {
        this.conflict.set(true);
        this.banner.set('Someone else changed this expense while you were editing.');
      } else {
        this.banner.set(messageFrom(e));
      }
    } finally {
      this.saving.set(false);
    }
  }

  async reload(): Promise<void> {
    const e = this.expense();
    if (!e) return;
    try {
      this.fill(await firstValueFrom(this.api.expense(e.id)));
      this.banner.set('');
      this.conflict.set(false);
    } catch (err) {
      this.banner.set(messageFrom(err));
    }
  }
}