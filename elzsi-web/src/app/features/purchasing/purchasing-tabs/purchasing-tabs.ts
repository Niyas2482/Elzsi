import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-purchasing-tabs',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './purchasing-tabs.html',
  styleUrl: './purchasing-tabs.scss',
})
export class PurchasingTabs {
  private readonly auth = inject(AuthService);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
}