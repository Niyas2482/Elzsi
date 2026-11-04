import { Routes } from '@angular/router';
import { guestGuard, panelGuard } from './core/guards/panel.guard';
import { permissionGuard } from './core/guards/permission.guard';

const loginPage = () => import('./features/auth/login-page/login-page').then((m) => m.LoginPage);
const dashboardPage = () => import('./features/dashboard/dashboard-page/dashboard-page').then((m) => m.DashboardPage);
const projectRoutes = () => import('./features/projects/project.routes').then((m) => m.PROJECT_ROUTES);
const workerRoutes = () => import('./features/workers/worker.routes').then((m) => m.WORKER_ROUTES);
const taskRoutes = () => import('./features/tasks/task.routes').then((m) => m.TASK_ROUTES);
const attendanceRoutes = () => import('./features/attendance/attendance.routes').then((m) => m.ATTENDANCE_ROUTES);
const subcontractorRoutes = () => import('./features/subcontractors/subcontractor.routes').then((m) => m.SUBCONTRACTOR_ROUTES);
const contractRoutes = () => import('./features/subcontractors/subcontractor.routes').then((m) => m.CONTRACT_ROUTES);
const siteReportRoutes = () => import('./features/site-reports/site-report.routes').then((m) => m.SITE_REPORT_ROUTES);
const inventoryRoutes = () => import('./features/inventory/inventory.routes').then((m) => m.INVENTORY_ROUTES);
const purchasingRoutes = () => import('./features/purchasing/purchasing.routes').then((m) => m.PURCHASING_ROUTES);
const financeRoutes = () => import('./features/finance/finance.routes').then((m) => m.FINANCE_ROUTES);
const tradesPage = () => import('./features/trades/trades-page/trades-page').then((m) => m.TradesPage);

// The pages every signed-in user of a panel can reach. Each one is also checked by its permission.
const shared = [
  { path: '', pathMatch: 'full' as const, redirectTo: 'dashboard' },
  { path: 'dashboard', loadComponent: dashboardPage },
  { path: 'projects', loadChildren: projectRoutes },
  { path: 'tasks', canActivate: [permissionGuard('tasks.read')], loadChildren: taskRoutes },
  { path: 'attendance', canActivate: [permissionGuard('attendance.read')], loadChildren: attendanceRoutes },
  { path: 'site-reports', canActivate: [permissionGuard('sitereports.read')], loadChildren: siteReportRoutes },
  { path: 'inventory', canActivate: [permissionGuard('inventory.read')], loadChildren: inventoryRoutes },
  { path: 'purchasing', canActivate: [permissionGuard('purchasing.read')], loadChildren: purchasingRoutes },
  { path: 'finance', canActivate: [permissionGuard('finance.read')], loadChildren: financeRoutes },
  { path: 'workers', loadChildren: workerRoutes },
  { path: 'subcontractors', canActivate: [permissionGuard('subcontractors.read')], loadChildren: subcontractorRoutes },
  { path: 'contracts', canActivate: [permissionGuard('contracts.read')], loadChildren: contractRoutes },
];

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'admin/login' },

  { path: 'admin/login', canActivate: [guestGuard('Admin')], data: { panel: 'Admin' }, loadComponent: loginPage },
  { path: 'manager/login', canActivate: [guestGuard('Manager')], data: { panel: 'Manager' }, loadComponent: loginPage },

  {
    path: 'admin',
    canActivate: [panelGuard('Admin')],
    loadComponent: () => import('./layouts/admin-layout/admin-layout').then((m) => m.AdminLayout),
    children: [
      ...shared,
      { path: 'trades', canActivate: [permissionGuard('trades.manage')], loadComponent: tradesPage },
    ],
  },
  {
    path: 'manager',
    canActivate: [panelGuard('Manager')],
    loadComponent: () => import('./layouts/manager-layout/manager-layout').then((m) => m.ManagerLayout),
    children: [...shared],
  },

  { path: '**', redirectTo: 'admin/login' },
];