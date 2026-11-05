import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const stock = () => import('./stock-page/stock-page').then((m) => m.StockPage);
const movements = () => import('./movements-page/movements-page').then((m) => m.MovementsPage);
const movementForm = () => import('./movement-form-page/movement-form-page').then((m) => m.MovementFormPage);
const count = () => import('./count-page/count-page').then((m) => m.CountPage);
const materials = () => import('./materials-page/materials-page').then((m) => m.MaterialsPage);
const materialForm = () => import('./material-form-page/material-form-page').then((m) => m.MaterialFormPage);
const materialDetail = () => import('./material-detail-page/material-detail-page').then((m) => m.MaterialDetailPage);
const setup = () => import('./setup-page/setup-page').then((m) => m.SetupPage);

export const INVENTORY_ROUTES: Routes = [
  { path: '', loadComponent: stock },
  { path: 'movements', loadComponent: movements },
  { path: 'movements/new', canActivate: [permissionGuard('inventory.write')], canDeactivate: [unsavedChangesGuard], loadComponent: movementForm },
  { path: 'count', canActivate: [permissionGuard('inventory.adjust')], canDeactivate: [unsavedChangesGuard], loadComponent: count },
  { path: 'materials', loadComponent: materials },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'materials/new', canActivate: [permissionGuard('inventory.master')], canDeactivate: [unsavedChangesGuard], loadComponent: materialForm },
  { path: 'materials/:id', loadComponent: materialDetail },
  { path: 'materials/:id/edit', canActivate: [permissionGuard('inventory.master')], canDeactivate: [unsavedChangesGuard], loadComponent: materialForm },
  { path: 'setup', canActivate: [permissionGuard('inventory.master')], loadComponent: setup },
];