import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NotificationBell } from '../../shared/components/notification-bell/notification-bell';
import { NotificationService } from '../../core/services/notification.service';
import { AuthService } from '../../core/auth/auth.service';
import { NAV_ICONS } from '../shell/nav-icons';

interface NavItem { path: string; label: string; icon: string; }

@Component({
  selector: 'app-manager-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, NotificationBell],
  templateUrl: './manager-layout.html',
  styleUrl: './manager-layout.scss',
})
export class ManagerLayout implements OnInit, OnDestroy {
  private readonly auth = inject(AuthService);
  private readonly ns   = inject(NotificationService);

  readonly menuOpen = signal(false);
  readonly icons    = NAV_ICONS;
  readonly user     = this.auth.user;

  readonly navItems: NavItem[] = [
    { path: '/manager/dashboard',      label: 'Dashboard',      icon: NAV_ICONS.dashboard },
    { path: '/manager/projects',       label: 'Projects',       icon: NAV_ICONS.projects },
    { path: '/manager/tasks',          label: 'Tasks',          icon: NAV_ICONS.tasks },
    { path: '/manager/workers',        label: 'Workers',        icon: NAV_ICONS.workers },
    { path: '/manager/attendance',     label: 'Attendance',     icon: NAV_ICONS.attendance },
    { path: '/manager/site-reports',   label: 'Site reports',   icon: NAV_ICONS.sitereports },
    { path: '/manager/subcontractors', label: 'Subcontractors', icon: NAV_ICONS.subcontractors },
    { path: '/manager/contracts',      label: 'Contracts',      icon: NAV_ICONS.subcontractors },
    { path: '/manager/inventory',      label: 'Inventory',      icon: NAV_ICONS.inventory },
    { path: '/manager/purchasing',     label: 'Purchasing',     icon: NAV_ICONS.purchasing },
    { path: '/manager/finance',        label: 'Finance',        icon: NAV_ICONS.finance },
  ];

  ngOnInit()   { this.ns.startPolling(); }
  ngOnDestroy(){ this.ns.stopPolling(); }

  closeMenu()  { this.menuOpen.set(false); }
  toggleMenu() { this.menuOpen.update(v => !v); }
  logout()     { void this.auth.logout(); }
}