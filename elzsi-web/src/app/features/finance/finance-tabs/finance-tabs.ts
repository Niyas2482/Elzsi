import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-finance-tabs',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './finance-tabs.html',
  styleUrl: './finance-tabs.scss',
})
export class FinanceTabs {
  private readonly auth = inject(AuthService);
  readonly base     = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canManage = computed(() => this.auth.hasPermission('finance.manage'));
}