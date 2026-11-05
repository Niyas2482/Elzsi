import { Component, computed, input } from '@angular/core';
import { WORKER_STATUS_ICON, WORKER_STATUS_LABEL } from '../worker.constants';
import { WorkerStatus } from '../worker.models';

@Component({
  selector: 'app-worker-status-badge',
  templateUrl: './worker-status-badge.html',
  styleUrl: './worker-status-badge.scss',
})
export class WorkerStatusBadge {
  readonly status = input.required<WorkerStatus>();
  readonly label = computed(() => WORKER_STATUS_LABEL[this.status()]);
  readonly icon = computed(() => WORKER_STATUS_ICON[this.status()]);
}