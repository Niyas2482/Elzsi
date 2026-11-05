import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const list = () => import('./task-list-page/task-list-page').then((m) => m.TaskListPage);
const form = () => import('./task-form-page/task-form-page').then((m) => m.TaskFormPage);
const detail = () => import('./task-detail-page/task-detail-page').then((m) => m.TaskDetailPage);

export const TASK_ROUTES: Routes = [
  { path: '', loadComponent: list },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'new', canActivate: [permissionGuard('tasks.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
  { path: ':id', loadComponent: detail },
  { path: ':id/edit', canActivate: [permissionGuard('tasks.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
];