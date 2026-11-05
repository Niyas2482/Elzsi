import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const requests = () => import('./requests-page/requests-page').then((m) => m.RequestsPage);
const requestForm = () => import('./request-form-page/request-form-page').then((m) => m.RequestFormPage);
const requestDetail = () => import('./request-detail-page/request-detail-page').then((m) => m.RequestDetailPage);
const quotationForm = () => import('./quotation-form-page/quotation-form-page').then((m) => m.QuotationFormPage);
const orders = () => import('./orders-page/orders-page').then((m) => m.OrdersPage);
const orderForm = () => import('./order-form-page/order-form-page').then((m) => m.OrderFormPage);
const orderDetail = () => import('./order-detail-page/order-detail-page').then((m) => m.OrderDetailPage);
const receipts = () => import('./receipts-page/receipts-page').then((m) => m.ReceiptsPage);
const receiptForm = () => import('./receipt-form-page/receipt-form-page').then((m) => m.ReceiptFormPage);
const receiptDetail = () => import('./receipt-detail-page/receipt-detail-page').then((m) => m.ReceiptDetailPage);
const suppliers = () => import('./suppliers-page/suppliers-page').then((m) => m.SuppliersPage);
const supplierForm = () => import('./supplier-form-page/supplier-form-page').then((m) => m.SupplierFormPage);

const request = permissionGuard('purchasing.request');
const manage = permissionGuard('purchasing.manage');
const receive = permissionGuard('purchasing.receive');

export const PURCHASING_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'requests' },

  // Purchase requests. 'new' routes must stay above ':id', or "new" would be read as an id.
  { path: 'requests', loadComponent: requests },
  { path: 'requests/new', canActivate: [request], canDeactivate: [unsavedChangesGuard], loadComponent: requestForm },
  { path: 'requests/:requestId/quotations/new', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: quotationForm },
  { path: 'requests/:requestId/orders/new', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: orderForm },
  { path: 'requests/:id', loadComponent: requestDetail },
  { path: 'requests/:id/edit', canActivate: [request], canDeactivate: [unsavedChangesGuard], loadComponent: requestForm },
  { path: 'quotations/:id/edit', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: quotationForm },

  // Purchase orders
  { path: 'orders', loadComponent: orders },
  { path: 'orders/:id', loadComponent: orderDetail },
  { path: 'orders/:id/edit', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: orderForm },
  { path: 'orders/:orderId/receive', canActivate: [receive], canDeactivate: [unsavedChangesGuard], loadComponent: receiptForm },

  // Goods receipts
  { path: 'receipts', loadComponent: receipts },
  { path: 'receipts/:id', loadComponent: receiptDetail },

  // Suppliers
  { path: 'suppliers', loadComponent: suppliers },
  { path: 'suppliers/new', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: supplierForm },
  { path: 'suppliers/:id/edit', canActivate: [manage], canDeactivate: [unsavedChangesGuard], loadComponent: supplierForm },
];