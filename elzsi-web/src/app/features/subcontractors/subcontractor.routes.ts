import { Routes } from '@angular/router';
import { permissionGuard } from '../../core/guards/permission.guard';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const subList = () => import('./subcontractors-page/subcontractors-page').then((m) => m.SubcontractorsPage);
const subForm = () => import('./subcontractor-form-page/subcontractor-form-page').then((m) => m.SubcontractorFormPage);
const subDetail = () => import('./subcontractor-detail-page/subcontractor-detail-page').then((m) => m.SubcontractorDetailPage);
const contractList = () => import('./contracts-page/contracts-page').then((m) => m.ContractsPage);
const contractForm = () => import('./contract-form-page/contract-form-page').then((m) => m.ContractFormPage);
const contractDetail = () => import('./contract-detail-page/contract-detail-page').then((m) => m.ContractDetailPage);

export const SUBCONTRACTOR_ROUTES: Routes = [
  { path: '', loadComponent: subList },
  // 'new' must stay above ':id', or "new" would be read as an id.
  { path: 'new', canActivate: [permissionGuard('subcontractors.write')], canDeactivate: [unsavedChangesGuard], loadComponent: subForm },
  { path: ':id', loadComponent: subDetail },
  { path: ':id/edit', canActivate: [permissionGuard('subcontractors.write')], canDeactivate: [unsavedChangesGuard], loadComponent: subForm },
];

export const CONTRACT_ROUTES: Routes = [
  { path: '', loadComponent: contractList },
  { path: 'new', canActivate: [permissionGuard('contracts.write')], canDeactivate: [unsavedChangesGuard], loadComponent: contractForm },
  { path: ':id', loadComponent: contractDetail },
  { path: ':id/edit', canActivate: [permissionGuard('contracts.write')], canDeactivate: [unsavedChangesGuard], loadComponent: contractForm },
];