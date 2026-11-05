import { Routes } from '@angular/router';
import { guestGuard, panelGuard } from './core/guards/panel.guard';
import { permissionGuard } from './core/guards/permission.guard';

const loginPage         = () => import('./features/auth/login-page/login-page').then(m => m.LoginPage);
const forgotPage        = () => import('./features/auth/forgot-password-page/forgot-password-page').then(m => m.ForgotPasswordPage);
const resetPage         = () => import('./features/auth/reset-password-page/reset-password-page').then(m => m.ResetPasswordPage);
const dashboardPage     = () => import('./features/dashboard/dashboard-page/dashboard-page').then(m => m.DashboardPage);
const projectRoutes     = () => import('./features/projects/project.routes').then(m => m.PROJECT_ROUTES);
const clientRoutes = () => import('./features/clients/clients.routes').then(m => m.CLIENT_ROUTES);
const workerRoutes      = () => import('./features/workers/worker.routes').then(m => m.WORKER_ROUTES);
const taskRoutes        = () => import('./features/tasks/task.routes').then(m => m.TASK_ROUTES);
const attendanceRoutes  = () => import('./features/attendance/attendance.routes').then(m => m.ATTENDANCE_ROUTES);
const subcontractorRoutes = () => import('./features/subcontractors/subcontractor.routes').then(m => m.SUBCONTRACTOR_ROUTES);
const contractRoutes    = () => import('./features/subcontractors/subcontractor.routes').then(m => m.CONTRACT_ROUTES);
const siteReportRoutes  = () => import('./features/site-reports/site-report.routes').then(m => m.SITE_REPORT_ROUTES);
const inventoryRoutes   = () => import('./features/inventory/inventory.routes').then(m => m.INVENTORY_ROUTES);
const purchasingRoutes  = () => import('./features/purchasing/purchasing.routes').then(m => m.PURCHASING_ROUTES);
const financeRoutes     = () => import('./features/finance/finance.routes').then(m => m.FINANCE_ROUTES);
const tradesPage        = () => import('./features/trades/trades-page/trades-page').then(m => m.TradesPage);
const managerRoutes     = () => import('./features/managers/managers.routes').then(m => m.MANAGER_ROUTES);
const auditLogPage      = () => import('./features/admin/audit-log-page/audit-log-page').then(m => m.AuditLogPage);
const systemStatusPage  = () => import('./features/admin/system-status-page/system-status-page').then(m => m.SystemStatusPage);
const deploymentPage    = () => import('./features/admin/deployment-guide-page/deployment-guide-page').then(m => m.DeploymentGuidePage);

// Routes available to BOTH admin and manager panels
const shared: Routes = [
  { path: '',             pathMatch: 'full', redirectTo: 'dashboard' },
  { path: 'dashboard',   loadComponent: dashboardPage },
  { path: 'projects',    loadChildren: projectRoutes },
  { path: 'workers',     loadChildren: workerRoutes },
  { path: 'tasks',       canActivate: [permissionGuard('tasks.read')],           loadChildren: taskRoutes },
  { path: 'attendance',  canActivate: [permissionGuard('attendance.read')],      loadChildren: attendanceRoutes },
  { path: 'site-reports',canActivate: [permissionGuard('sitereports.read')],     loadChildren: siteReportRoutes },
  { path: 'subcontractors', canActivate: [permissionGuard('subcontractors.read')], loadChildren: subcontractorRoutes },
  { path: 'contracts',   canActivate: [permissionGuard('contracts.read')],       loadChildren: contractRoutes },
  { path: 'inventory',   canActivate: [permissionGuard('inventory.read')],       loadChildren: inventoryRoutes },
  { path: 'purchasing',  canActivate: [permissionGuard('purchasing.read')],      loadChildren: purchasingRoutes },
  { path: 'finance',     canActivate: [permissionGuard('finance.read')],         loadChildren: financeRoutes },
];

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'admin/login' },

  // Auth pages — no layout needed
// Auth pages — no layout needed
  { path: 'admin/login',             canActivate: [guestGuard('Admin')],   data: { panel: 'Admin' },   loadComponent: loginPage },
  { path: 'admin/forgot-password',   canActivate: [guestGuard('Admin')],   data: { panel: 'Admin' },   loadComponent: forgotPage },
  { path: 'admin/reset-password',    canActivate: [guestGuard('Admin')],   data: { panel: 'Admin' },   loadComponent: resetPage },
  
  { path: 'manager/login',           canActivate: [guestGuard('Manager')], data: { panel: 'Manager' }, loadComponent: loginPage },
  { path: 'manager/forgot-password', canActivate: [guestGuard('Manager')], data: { panel: 'Manager' }, loadComponent: forgotPage },
  { path: 'manager/reset-password',  canActivate: [guestGuard('Manager')], data: { panel: 'Manager' }, loadComponent: resetPage },

  // Admin panel — everything shared + admin-only extras
  {
    path: 'admin',
    canActivate: [panelGuard('Admin')],
    loadComponent: () => import('./layouts/admin-layout/admin-layout').then(m => m.AdminLayout),
    children: [
      ...shared,
      // Admin-only routes
      { path: 'clients',          canActivate: [permissionGuard('clients.read')],  loadChildren: clientRoutes },
      { path: 'trades',           canActivate: [permissionGuard('trades.manage')], loadComponent: tradesPage },
      { path: 'managers',         loadChildren: managerRoutes },
      { path: 'audit-log',        canActivate: [permissionGuard('audit.read')],    loadComponent: auditLogPage },
      { path: 'system-status',    loadComponent: systemStatusPage },
      { path: 'deployment-guide', loadComponent: deploymentPage },
    ],
  },

  // Manager panel — shared routes only
  {
    path: 'manager',
    canActivate: [panelGuard('Manager')],
    loadComponent: () => import('./layouts/manager-layout/manager-layout').then(m => m.ManagerLayout),
    children: [...shared],
  },

  { path: '**', redirectTo: 'admin/login' },
];