import { DOCUMENT } from '@angular/common';
import { Component, DestroyRef, ElementRef, HostListener, computed, effect, inject, input, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { NAV_ICONS } from './nav-icons';

export interface NavItem {
  path: string;
  label: string;
  icon: string;   // an SVG path from NAV_ICONS
}

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly doc = inject(DOCUMENT);

  readonly nav = input.required<NavItem[]>();
  readonly panelLabel = input.required<string>();

  readonly icons = NAV_ICONS;
  readonly menuOpen = signal(false);

  private readonly menuBtn = viewChild.required<ElementRef<HTMLButtonElement>>('menuBtn');
  private readonly mainEl = viewChild.required<ElementRef<HTMLElement>>('mainEl');

  readonly initials = computed(() => {
    const name = this.auth.user()?.fullName ?? '';
    return name.split(/\s+/).filter(Boolean).slice(0, 2).map((p) => p[0].toUpperCase()).join('') || '?';
  });

  constructor() {
    // Close the menu whenever the page changes.
    this.router.events
      .pipe(filter((e) => e instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => this.menuOpen.set(false));

    // Stop the page behind the menu from scrolling while it is open.
    effect(() => this.doc.body.classList.toggle('no-scroll', this.menuOpen()));
    inject(DestroyRef).onDestroy(() => this.doc.body.classList.remove('no-scroll'));
  }

  toggleMenu(): void { this.menuOpen.update((v) => !v); }
  closeMenu(): void { this.menuOpen.set(false); }

  focusMain(): void { this.mainEl().nativeElement.focus(); }

  @HostListener('document:keydown.escape')
  onEscape(): void {
    if (!this.menuOpen()) return;
    this.menuOpen.set(false);
    this.menuBtn().nativeElement.focus();
  }

  @HostListener('window:resize')
  onResize(): void {
    if ((this.doc.defaultView?.innerWidth ?? 0) > 900) this.menuOpen.set(false);
  }
}