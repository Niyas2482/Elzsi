import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal, viewChild } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { LookupItem } from '../../../core/models/common.models';
import { messageFrom } from '../../../core/services/error-message';
import { LookupApi } from '../../../core/services/lookup.api';
import { ToastService } from '../../../core/services/toast.service';
import { ConfirmDialog } from '../../../shared/components/confirm-dialog/confirm-dialog';
import { ALLOWED_NEXT, STATUS_LABEL } from '../project.constants';
import { ProjectListState } from '../project-list-state';
import { ProjectDto, ProjectMember, ProjectStatus } from '../project.models';
import { StatusBadge } from '../project-status-badge/project-status-badge';
import { ProjectsApi } from '../projects.api';

@Component({
  selector: 'app-project-detail-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, StatusBadge, ConfirmDialog],
  templateUrl: './project-detail-page.html',
  styleUrl: './project-detail-page.scss',
})
export class ProjectDetailPage implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ProjectsApi);
  private readonly lookup = inject(LookupApi);
  private readonly auth = inject(AuthService);
  private readonly toast = inject(ToastService);
  readonly listState = inject(ProjectListState);

  private readonly dialog = viewChild.required(ConfirmDialog);

  readonly project = signal<ProjectDto | null>(null);
  readonly members = signal<ProjectMember[]>([]);
  private readonly allUsers = signal<LookupItem[]>([]);

  readonly loading = signal(true);
  readonly error = signal('');
  readonly membersError = signal('');
  readonly busy = signal(false);
  readonly tab = signal<'overview' | 'members'>('overview');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);
  readonly label = (s: ProjectStatus) => STATUS_LABEL[s];

  readonly canWrite = computed(() => this.auth.hasPermission('projects.write'));
  readonly canEdit = computed(() => this.canWrite() && this.project()?.status !== 'Completed');
  readonly canAddMembers = computed(() => this.canWrite() && this.auth.hasPermission('users.read'));
  readonly nextStatuses = computed(() => {
    const p = this.project();
    return p ? ALLOWED_NEXT[p.status] : [];
  });
  readonly candidates = computed(() =>
    this.allUsers().filter((u) => !this.members().some((m) => m.userId === u.id)),
  );

  private id = 0;

  async ngOnInit(): Promise<void> {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!Number.isInteger(id) || id < 1) {
      this.error.set('Project not found.');
      this.loading.set(false);
      return;
    }
    this.id = id;

    try {
      const [p, m] = await Promise.all([firstValueFrom(this.api.get(id)), firstValueFrom(this.api.members(id))]);
      this.project.set(p);
      this.members.set(m);
    } catch (e) {
      this.error.set(messageFrom(e));
      return;
    } finally {
      this.loading.set(false);
    }

    // The user list only matters for admins who can add members. A failure here must not block the page.
    if (this.canAddMembers()) {
      try {
        this.allUsers.set(await firstValueFrom(this.lookup.users()));
      } catch {
        this.membersError.set('Could not load the list of users to add.');
      }
    }
  }

  async changeStatus(next: ProjectStatus): Promise<void> {
    const p = this.project();
    if (!p || this.busy()) return;

    const final = next === 'Completed';
    const ok = await this.dialog().ask({
      title: `Move to ${STATUS_LABEL[next]}?`,
      message: final
        ? 'A completed project can no longer be edited or reopened.'
        : `The status will change from ${STATUS_LABEL[p.status]} to ${STATUS_LABEL[next]}.`,
      confirmLabel: 'Change status',
      danger: final,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      this.project.set(await firstValueFrom(this.api.changeStatus(p.id, next)));
      this.toast.success(`Status changed to ${STATUS_LABEL[next]}.`);
    } catch (e) {
      this.toast.error(messageFrom(e));
      await this.refreshProject();                         // someone else may have changed it
    } finally {
      this.busy.set(false);
    }
  }

  async addMember(pick: HTMLSelectElement): Promise<void> {
    const userId = Number(pick.value);
    if (!userId) {
      this.toast.error('Select a user first.');
      return;
    }
    if (this.busy()) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.addMember(this.id, userId));
      this.members.set(await firstValueFrom(this.api.members(this.id)));
      pick.value = '0';
      this.toast.success('Member added.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  async removeMember(m: ProjectMember): Promise<void> {
    if (this.busy()) return;
    const ok = await this.dialog().ask({
      title: 'Remove member?',
      message: `${m.fullName} will lose access to this project. Their history is kept.`,
      confirmLabel: 'Remove',
      danger: true,
    });
    if (!ok) return;

    this.busy.set(true);
    try {
      await firstValueFrom(this.api.removeMember(this.id, m.userId));
      this.members.set(await firstValueFrom(this.api.members(this.id)));
      this.toast.success('Member removed.');
    } catch (e) {
      this.toast.error(messageFrom(e));
    } finally {
      this.busy.set(false);
    }
  }

  private async refreshProject(): Promise<void> {
    try {
      this.project.set(await firstValueFrom(this.api.get(this.id)));
    } catch {
      /* the page keeps showing what it has */
    }
  }
}