import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const expenses      = () => import('./expenses-page/expenses-page').then(m => m.ExpensesPage);
const expForm       = () => import('./expense-form-page/expense-form-page').then(m => m.ExpenseFormPage);
const expDetail     = () => import('./expense-detail-page/expense-detail-page').then(m => m.ExpenseDetailPage);
const budgets       = () => import('./budgets-page/budgets-page').then(m => m.BudgetsPage);
const setup         = () => import('./finance-setup-page/finance-setup-page').then(m => m.FinanceSetupPage);
const bills         = () => import('./bills-page/bills-page').then(m => m.BillsPage);
const billForm      = () => import('./bill-form-page/bill-form-page').then(m => m.BillFormPage);
const billDetail    = () => import('./bill-detail-page/bill-detail-page').then(m => m.BillDetailPage);
const payments      = () => import('./payments-page/payments-page').then(m => m.PaymentsPage);
const invoices      = () => import('./invoices-page/invoices-page').then(m => m.InvoicesPage);
const invoiceForm   = () => import('./invoice-form-page/invoice-form-page').then(m => m.InvoiceFormPage);
const invoiceDetail = () => import('./invoice-detail-page/invoice-detail-page').then(m => m.InvoiceDetailPage);
const clientReceipts = () => import('./client-receipts-page/client-receipts-page').then(m => m.ClientReceiptsPage);
const pcAccounts = () => import('./petty-cash-page/petty-cash-page').then(m => m.PettyCashPage);
const pcLedger   = () => import('./petty-cash-ledger-page/petty-cash-ledger-page').then(m => m.PettyCashLedgerPage);
const pcForm     = () => import('./petty-cash-form-page/petty-cash-form-page').then(m => m.PettyCashFormPage);

const req    = permissionGuard('finance.request');
const manage = permissionGuard('finance.manage');

export const FINANCE_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'expenses' },
  { path: 'expenses',            loadComponent: expenses },
  { path: 'expenses/new',        canActivate: [req],    canDeactivate: [unsavedChangesGuard], loadComponent: expForm },
  { path: 'expenses/:id',        loadComponent: expDetail },
  { path: 'expenses/:id/edit',   canActivate: [req],    canDeactivate: [unsavedChangesGuard], loadComponent: expForm },
  { path: 'budgets',             loadComponent: budgets },
  { path: 'bills',               loadComponent: bills },
  { path: 'bills/new',           canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: billForm },
  { path: 'bills/:id',           loadComponent: billDetail },
  { path: 'bills/:id/edit',      canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: billForm },
  { path: 'payments',            loadComponent: payments },
  { path: 'invoices',            loadComponent: invoices },
  { path: 'invoices/new',        canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: invoiceForm },
  { path: 'invoices/:id',        loadComponent: invoiceDetail },
  { path: 'invoices/:id/edit',   canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: invoiceForm },
  { path: 'client-receipts',     loadComponent: clientReceipts },
  { path: 'setup',               canActivate: [manage], loadComponent: setup },
  { path: 'petty-cash',             loadComponent: pcAccounts },
{ path: 'petty-cash/new',         canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: pcForm },
{ path: 'petty-cash/:id',         loadComponent: pcLedger },
{ path: 'petty-cash/:id/edit',    canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: pcForm },
];