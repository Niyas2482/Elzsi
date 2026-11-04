import { Component } from '@angular/core';
import { NAV_ICONS } from '../shell/nav-icons';
import { NavItem, Shell } from '../shell/shell';

@Component({
  selector: 'app-manager-layout',
  imports: [Shell],
  templateUrl: './manager-layout.html',
  styleUrl: './manager-layout.scss',
})
export class ManagerLayout {
  readonly nav: NavItem[] = [
    { path: '/manager/dashboard', label: 'Dashboard', icon: NAV_ICONS.dashboard },
    { path: '/manager/projects', label: 'Projects', icon: NAV_ICONS.projects },
    { path: '/manager/tasks', label: 'Tasks', icon: NAV_ICONS.tasks },
    { path: '/manager/attendance', label: 'Attendance', icon: NAV_ICONS.attendance },
    { path: '/manager/site-reports', label: 'Site reports', icon: NAV_ICONS.reports },
    { path: '/manager/inventory', label: 'Inventory', icon: NAV_ICONS.inventory },
    { path: '/manager/purchasing', label: 'Purchasing', icon: NAV_ICONS.purchasing },
    { path: '/manager/finance', label: 'Finance', icon: NAV_ICONS.finance },
    { path: '/manager/workers', label: 'Workers', icon: NAV_ICONS.workers },
    { path: '/manager/subcontractors', label: 'Subcontractors', icon: NAV_ICONS.subcontractors },
    { path: '/manager/contracts', label: 'Contracts', icon: NAV_ICONS.contracts },
  ];
}