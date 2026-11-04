import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { messageFrom } from '../../../core/services/error-message';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { FinanceApi } from '../finance.api';
import { MAX_AMOUNT, decimalsOk } from '../finance.constants';
import { ApprovalLimitDto, ExpenseCategoryDto, UserLite } from '../finance.models';
import { FinanceTabs } from '../finance-tabs/finance-tabs';

type Tab = 'categories' | 'limits';

@Component({
  selector: 'app-finance-setup-page',
  imports: [CurrencyPipe, DatePipe, ConfirmDialog, FinanceTabs],
  templateUrl: './finance-setup-page.html',
})
export class FinanceSetupPage implements OnInit {
  private readonly api = inject(FinanceApi);
  private readonly toast = inject(ToastService);
  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly tab = signal<Tab>('categories');
  readonly categories = signal<ExpenseCategoryDto[]>([]);
  readonly limits = signal<ApprovalLimitDto[]>([]);
  readonly users = signal<UserLite[]>([]);
  readonly usersError = signal('');

  readonly loading = signal(true);
  readonly error = signal('');
  readonly busy = signal(false);
  readonly formError = signal('');

  // categories
  readonly newCategory = signal('');
  readonly editingCategoryId = signal<number | null>(null);
  readonly editName = signal('');

  // limits
  readonly selUser = signal(0);
  readonly selAmount = signal<number | null>(null);
  readonly editingUserId = signal<number | null>(null);
  readonly editAmount = signal<number | null>(null);

  // Admins can approve any amount and need no limit.
  readonly candidates = computed(() => this.users().filter((u) => !(u.roles ?? []).includes('Admin')));
  readonly userName = (u: UserLite) => u.fullName || u.email || `User ${u.id}`;

  ngOnInit(): void {
    void this.load();
  }

  setTab(t: Tab): void { this.tab.set(t); this.formError.set(''); this.editingCategoryId.set(null); this.editingUserId.set(null); }

  async load(): Promise<void> {
    this.error.set('');
    try {
      const [categories, limits] = await Promise.all([firstValueFrom(this.api.categories(true)), firstValueFrom(this.api.limits())]);
      this.categories.set(categories);
      this.limits.set(limits);
      try { this.users.set((await firstValueFrom(this.api.users())).items); this.usersError.set(''); }
      catch (e) { this.usersError.set(`The list of people could not be loaded: ${messageFrom(e)}`); }
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }

  /** Runs an action, shows the result, and reloads the lists. */
  private async run(action: () => Promise<void>, success: string, onFail?: (e: unknown) => void): Promise<boolean> {
    if (this.busy()) return false;
    this.busy.set(true);
    try {
      await action();
      this.toast.success(success);
      await this.load();
      return true;
    } catch (e) {
      if (onFail) onFail(e); else this.toast.error(messageFrom(e));
      return false;
    } finally {
      this.busy.set(false);
    }
  }

  private val(e: Event): string { return (e.target as HTMLInputElement).value; }

  // ---------- categories ----------
  onNewCategory(e: Event): void { this.newCategory.set(this.val(e)); }
  onEditName(e: Event): void { this.editName.set(this.val(e)); }

  async addCategory(): Promise<void> {
    this.formError.set('');
    const name = this.newCategory().trim();
    if (!name) { this.formError.set('Enter a category name.'); return; }
    if (name.length > 100) { this.formError.set('The category name is too long (max 100).'); return; }
    const ok = await this.run(async () => { await firstValueFrom(this.api.createCategory(name)); }, 'Category added.', (e) => this.formError.set(messageFrom(e)));
    if (ok) this.newCategory.set('');
  }

  startEditCategory(c: ExpenseCategoryDto): void { this.editingCategoryId.set(c.id); this.editName.set(c.name); }

  async saveCategory(c: ExpenseCategoryDto): Promise<void> {
    const name = this.editName().trim();
    if (!name || name.length > 100) { this.toast.error('Enter a category name (up to 100 characters).'); return; }
    const ok = await this.run(async () => { await firstValueFrom(this.api.renameCategory(c.id, name)); }, 'Category renamed.');
    if (ok) this.editingCategoryId.set(null);
  }

  toggleCategory(c: ExpenseCategoryDto): Promise<boolean> {
    return this.run(
      async () => { await firstValueFrom(c.isActive ? this.api.deactivateCategory(c.id) : this.api.activateCategory(c.id)); },
      c.isActive ? 'Category switched off. Existing expenses and budgets are kept.' : 'Category switched on.',
    );
  }

  // ---------- approval limits ----------
  onSelUser(e: Event): void { this.selUser.set(Number(this.val(e))); }
  onSelAmount(e: Event): void { const v = this.val(e); this.selAmount.set(v === '' ? null : Number(v)); }
  onEditAmount(e: Event): void { const v = this.val(e); this.editAmount.set(v === '' ? null : Number(v)); }

  private amountProblem(a: number | null): string {
    if (a === null || Number.isNaN(a) || !(a > 0)) return 'The limit must be more than zero.';
    if (!decimalsOk(a, 2)) return 'At most 2 decimal places.';
    if (a > MAX_AMOUNT) return 'The limit is too large.';
    return '';
  }

  async addLimit(): Promise<void> {
    this.formError.set('');
    if (!this.selUser()) { this.formError.set('Choose a person.'); return; }
    const problem = this.amountProblem(this.selAmount());
    if (problem) { this.formError.set(problem); return; }

    const userId = this.selUser();
    const amount = Number(this.selAmount());
    const ok = await this.run(async () => { await firstValueFrom(this.api.setLimit(userId, amount)); }, 'Approval limit saved.', (e) => this.formError.set(messageFrom(e)));
    if (ok) { this.selUser.set(0); this.selAmount.set(null); }
  }

  startEditLimit(l: ApprovalLimitDto): void { this.editingUserId.set(l.userId); this.editAmount.set(l.limit); }

  async saveLimit(l: ApprovalLimitDto): Promise<void> {
    const problem = this.amountProblem(this.editAmount());
    if (problem) { this.toast.error(problem); return; }
    const ok = await this.run(async () => { await firstValueFrom(this.api.setLimit(l.userId, Number(this.editAmount()))); }, 'Approval limit changed.');
    if (ok) this.editingUserId.set(null);
  }

  async removeLimit(l: ApprovalLimitDto): Promise<void> {
    if (this.busy()) return;
    const ok = await this.dialog().ask({
      title: `Take the approval right away from ${l.userName}?`,
      message: 'He can no longer approve expenses. Expenses he already approved stay approved.',
      confirmLabel: 'Remove the limit',
      danger: true,
    });
    if (!ok) return;
    await this.run(async () => { await firstValueFrom(this.api.removeLimit(l.userId)); }, 'Approval limit removed.');
  }
}