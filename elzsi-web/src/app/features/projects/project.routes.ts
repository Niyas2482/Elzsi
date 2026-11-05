import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const list = () => import('./project-list-page/project-list-page').then((m) => m.ProjectListPage);
const form = () => import('./project-form-page/project-form-page').then((m) => m.ProjectFormPage);
const detail = () => import('./project-detail-page/project-detail-page').then((m) => m.ProjectDetailPage);

export const PROJECT_ROUTES: Routes = [
  { path: '', loadComponent: list },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'new', canActivate: [permissionGuard('projects.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
  { path: ':id', loadComponent: detail },
  { path: ':id/edit', canActivate: [permissionGuard('projects.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
];