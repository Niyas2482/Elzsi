import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-inventory-tabs',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './inventory-tabs.html',
  styleUrl: './inventory-tabs.scss',
})
export class InventoryTabs {
  private readonly auth = inject(AuthService);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly canSetup = computed(() => this.auth.hasPermission('inventory.master'));

  // The "Stock" link stays active even when the address carries filters.
  readonly stockOptions = { paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' } as const;
}