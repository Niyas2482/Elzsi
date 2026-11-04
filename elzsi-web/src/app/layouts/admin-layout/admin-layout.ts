import { Component } from '@angular/core';
import { NAV_ICONS } from '../shell/nav-icons';
import { NavItem, Shell } from '../shell/shell';

@Component({
  selector: 'app-admin-layout',
  imports: [Shell],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.scss',
})
export class AdminLayout {
  readonly nav: NavItem[] = [
    { path: '/admin/dashboard', label: 'Dashboard', icon: NAV_ICONS.dashboard },
    { path: '/admin/projects', label: 'Projects', icon: NAV_ICONS.projects },
    { path: '/admin/tasks', label: 'Tasks', icon: NAV_ICONS.tasks },
    { path: '/admin/attendance', label: 'Attendance', icon: NAV_ICONS.attendance },
    { path: '/admin/site-reports', label: 'Site reports', icon: NAV_ICONS.reports },
    { path: '/admin/inventory', label: 'Inventory', icon: NAV_ICONS.inventory },
    { path: '/admin/purchasing', label: 'Purchasing', icon: NAV_ICONS.purchasing },
    { path: '/admin/finance', label: 'Finance', icon: NAV_ICONS.finance },
    { path: '/admin/workers', label: 'Workers', icon: NAV_ICONS.workers },
    { path: '/admin/trades', label: 'Trades', icon: NAV_ICONS.trades },
    { path: '/admin/subcontractors', label: 'Subcontractors', icon: NAV_ICONS.subcontractors },
    { path: '/admin/contracts', label: 'Contracts', icon: NAV_ICONS.contracts },
  ];
}