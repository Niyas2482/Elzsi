import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-attendance-tabs',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './attendance-tabs.html',
  styleUrl: './attendance-tabs.scss',
})
export class AttendanceTabs {
  private readonly auth = inject(AuthService);
  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  // The day sheet link stays active even when the URL carries ?projectId=...&date=...
  readonly dayOptions = { paths: 'exact', queryParams: 'ignored', matrixParams: 'ignored', fragment: 'ignored' } as const;
}