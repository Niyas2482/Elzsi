import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const expenses = () => import('./expenses-page/expenses-page').then((m) => m.ExpensesPage);
const expenseForm = () => import('./expense-form-page/expense-form-page').then((m) => m.ExpenseFormPage);
const expenseDetail = () => import('./expense-detail-page/expense-detail-page').then((m) => m.ExpenseDetailPage);
const budgets = () => import('./budgets-page/budgets-page').then((m) => m.BudgetsPage);
const setup = () => import('./finance-setup-page/finance-setup-page').then((m) => m.FinanceSetupPage);

export const FINANCE_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'expenses' },
  { path: 'expenses', loadComponent: expenses },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'expenses/new', canActivate: [permissionGuard('finance.request')], canDeactivate: [unsavedChangesGuard], loadComponent: expenseForm },
  { path: 'expenses/:id', loadComponent: expenseDetail },
  { path: 'expenses/:id/edit', canActivate: [permissionGuard('finance.request')], canDeactivate: [unsavedChangesGuard], loadComponent: expenseForm },
  { path: 'budgets', loadComponent: budgets },
  { path: 'setup', canActivate: [permissionGuard('finance.manage')], loadComponent: setup },
];