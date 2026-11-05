import { ProjectStatus } from './project.models';

export const PROJECT_STATUSES: ProjectStatus[] = ['Planning', 'InProgress', 'OnHold', 'Delayed', 'Completed'];

export const STATUS_LABEL: Record<ProjectStatus, string> = {
  Planning: 'Planning',
  InProgress: 'In progress',
  OnHold: 'On hold',
  Delayed: 'Delayed',
  Completed: 'Completed',
};

// Icons let status be understood without relying on colour alone.
export const STATUS_ICON: Record<ProjectStatus, string> = {
  Planning: '◔',
  InProgress: '▶',
  OnHold: '❚❚',
  Delayed: '⚠',
  Completed: '✔',
};

// Same rules as the API (ProjectStatusRules.cs). The API still checks them.
export const ALLOWED_NEXT: Record<ProjectStatus, ProjectStatus[]> = {
  Planning: ['InProgress', 'OnHold'],
  InProgress: ['OnHold', 'Delayed', 'Completed'],
  OnHold: ['InProgress'],
  Delayed: ['InProgress', 'OnHold', 'Completed'],
  Completed: [],
};

export const PROJECT_CATEGORIES = [
  'Residential', 'Commercial', 'Industrial', 'Infrastructure', 'Institutional', 'Renovation', 'Other',
];

export const PROJECT_CODE_PATTERN = /^[A-Za-z0-9][A-Za-z0-9\-_/]{1,29}$/;

// Sort keys the API understands.
export const SORT_KEYS = ['code', 'name', 'startdate', 'enddate', 'budget', 'status'];
export const PAGE_SIZES = [10, 20, 50, 100];