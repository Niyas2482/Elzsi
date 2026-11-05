import { Component, OnDestroy, OnInit, inject, signal } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { NotificationBell } from '../../shared/components/notification-bell/notification-bell';
import { NotificationService } from '../../core/services/notification.service';
import { AuthService } from '../../core/auth/auth.service';
import { NAV_ICONS } from '../shell/nav-icons';

@Component({
  selector: 'app-admin-layout',
  imports: [RouterLink, RouterLinkActive, RouterOutlet, NotificationBell],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.scss',
})
export class AdminLayout implements OnInit, OnDestroy {
  private readonly auth = inject(AuthService);
  private readonly ns   = inject(NotificationService);

  readonly menuOpen = signal(false);
  readonly icons    = NAV_ICONS;
  readonly user     = this.auth.user;   // ← auth.user not auth.currentUser

  ngOnInit()   { this.ns.startPolling(); }
  ngOnDestroy(){ this.ns.stopPolling(); }

  closeMenu()  { this.menuOpen.set(false); }
  toggleMenu() { this.menuOpen.update(v => !v); }
  logout()     { void this.auth.logout(); }
}