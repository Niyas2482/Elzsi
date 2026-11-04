import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const list = () => import('./site-reports-page/site-reports-page').then((m) => m.SiteReportsPage);
const form = () => import('./site-report-form-page/site-report-form-page').then((m) => m.SiteReportFormPage);
const detail = () => import('./site-report-detail-page/site-report-detail-page').then((m) => m.SiteReportDetailPage);

export const SITE_REPORT_ROUTES: Routes = [
  { path: '', loadComponent: list },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'new', canActivate: [permissionGuard('sitereports.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
  { path: ':id', loadComponent: detail },
  { path: ':id/edit', canActivate: [permissionGuard('sitereports.write')], canDeactivate: [unsavedChangesGuard], loadComponent: form },
];