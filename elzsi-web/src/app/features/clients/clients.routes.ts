import { Routes } from '@angular/router';

export const CLIENT_ROUTES: Routes = [
  { path: '', loadComponent: () => import('./clients-page/clients-page').then(m => m.ClientsPage) },
  { path: 'new', loadComponent: () => import('./client-form-page/client-form-page').then(m => m.ClientFormPage) },
  { path: ':id', loadComponent: () => import('./client-detail-page/client-detail-page').then(m => m.ClientDetailPage) },
  { path: ':id/edit', loadComponent: () => import('./client-form-page/client-form-page').then(m => m.ClientFormPage) },
];