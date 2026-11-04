import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Params, RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { messageFrom } from '../../../core/services/error-message';
import { InventoryApi } from '../../inventory/inventory.api';
import { ProjectDto, ProjectStatus } from '../../projects/project.models';
import { StatusBadge } from '../../projects/project-status-badge/project-status-badge';
import { ProjectsApi } from '../../projects/projects.api';
import { TaskSummary } from '../../tasks/task.models';
import { TasksApi } from '../../tasks/tasks.api';

interface Kpi {
  label: string;
  value: number | null;
  page: 'projects' | 'tasks' | 'inventory';
  query: Params;
  tone: 'navy' | 'blue' | 'green' | 'orange' | 'red';
}

@Component({
  selector: 'app-dashboard-page',
  imports: [RouterLink, DatePipe, CurrencyPipe, StatusBadge],
  templateUrl: './dashboard-page.html',
  styleUrl: './dashboard-page.scss',
})
export class DashboardPage implements OnInit {
  readonly auth = inject(AuthService);
  private readonly api = inject(ProjectsApi);
  private readonly tasksApi = inject(TasksApi);
  private readonly inventoryApi = inject(InventoryApi);

  readonly kpis = signal<Kpi[]>([]);
  readonly recent = signal<ProjectDto[]>([]);
  readonly loading = signal(true);
  readonly error = signal('');

  readonly base = computed(() => `/${(this.auth.panel() ?? 'Admin').toLowerCase()}`);

  async ngOnInit(): Promise<void> {
    const count = async (status: ProjectStatus | ''): Promise<number | null> => {
      try {
        return (await firstValueFrom(this.api.list({ pageSize: 1, status }))).totalCount;
      } catch {
        return null;                          // show a dash instead of breaking the page
      }
    };

    const loadTasks = async (): Promise<TaskSummary | null> => {
      try {
        return await firstValueFrom(this.tasksApi.summary());
      } catch {
        return null;
      }
    };

    const loadLowStock = async (): Promise<number | null> => {
      if (!this.auth.hasPermission('inventory.read')) return null;
      try {
        return (await firstValueFrom(this.inventoryApi.lowStock())).length;
      } catch {
        return null;
      }
    };

    const [total, inProgress, delayed, tasks, lowStock] = await Promise.all([
      count(''), count('InProgress'), count('Delayed'), loadTasks(), loadLowStock(),
    ]);

    const cards: Kpi[] = [
      { label: 'All projects', value: total, page: 'projects', query: {}, tone: 'navy' },
      { label: 'Projects in progress', value: inProgress, page: 'projects', query: { status: 'InProgress' }, tone: 'green' },
      { label: 'Projects delayed', value: delayed, page: 'projects', query: { status: 'Delayed' }, tone: 'orange' },
      { label: 'Open tasks', value: tasks ? tasks.total - tasks.completed : null, page: 'tasks', query: {}, tone: 'blue' },
      { label: 'Awaiting review', value: tasks ? tasks.underReview : null, page: 'tasks', query: { status: 'UnderReview' }, tone: 'navy' },
      { label: 'Overdue tasks', value: tasks ? tasks.overdue : null, page: 'tasks', query: { overdue: 'true' }, tone: 'red' },
    ];
    if (lowStock !== null) {
      cards.push({ label: 'Low-stock materials', value: lowStock, page: 'inventory', query: {}, tone: lowStock > 0 ? 'orange' : 'green' });
    }
    this.kpis.set(cards);

    try {
      this.recent.set((await firstValueFrom(this.api.list({ pageSize: 5 }))).items);
    } catch (e) {
      this.error.set(messageFrom(e));
    } finally {
      this.loading.set(false);
    }
  }
}