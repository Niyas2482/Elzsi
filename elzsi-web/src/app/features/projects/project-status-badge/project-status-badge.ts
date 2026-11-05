import { Component, computed, input } from '@angular/core';
import { STATUS_ICON, STATUS_LABEL } from '../project.constants';
import { ProjectStatus } from '../project.models';

@Component({
  selector: 'app-status-badge',
  templateUrl: './project-status-badge.html',
  styleUrl: './project-status-badge.scss',
})
export class StatusBadge {
  readonly status = input.required<ProjectStatus>();
  readonly label = computed(() => STATUS_LABEL[this.status()]);
  readonly icon = computed(() => STATUS_ICON[this.status()]);
}