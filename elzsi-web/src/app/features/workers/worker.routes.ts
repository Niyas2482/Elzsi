import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const list = () => import('./worker-list-page/worker-list-page').then((m) => m.WorkerListPage);
const form = () => import('./worker-form-page/worker-form-page').then((m) => m.WorkerFormPage);
const detail = () => import('./worker-detail-page/worker-detail-page').then((m) => m.WorkerDetailPage);

export const WORKER_ROUTES: Routes = [
  { path: '', loadComponent: list },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'new', canActivate: [permissionGuard('workers.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
  { path: ':id', loadComponent: detail },
  { path: ':id/edit', canActivate: [permissionGuard('workers.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
];