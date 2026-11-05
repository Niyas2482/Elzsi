import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const list   = () => import('./managers-page/managers-page').then(m => m.ManagersPage);
const form   = () => import('./manager-form-page/manager-form-page').then(m => m.ManagerFormPage);
const detail = () => import('./manager-detail-page/manager-detail-page').then(m => m.ManagerDetailPage);

export const MANAGER_ROUTES: Routes = [
  { path: '',          loadComponent: list },
  { path: 'new',       canActivate: [permissionGuard('users.manage')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
  { path: ':id',       loadComponent: detail },
  { path: ':id/edit',  canActivate: [permissionGuard('users.manage')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
];