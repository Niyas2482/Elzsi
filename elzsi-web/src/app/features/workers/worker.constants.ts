import { WageType, WorkerStatus } from './worker.models';

export const WAGE_TYPES: WageType[] = ['Daily', 'Hourly', 'Monthly', 'PieceRate'];

export const WAGE_LABEL: Record<WageType, string> = {
  Daily: 'Per day',
  Hourly: 'Per hour',
  Monthly: 'Per month',
  PieceRate: 'Per piece',
};

export const WAGE_UNIT: Record<WageType, string> = {
  Daily: '/ day',
  Hourly: '/ hour',
  Monthly: '/ month',
  PieceRate: '/ piece',
};

export const WORKER_STATUSES: WorkerStatus[] = ['Active', 'OnLeave', 'Left'];

export const WORKER_STATUS_LABEL: Record<WorkerStatus, string> = {
  Active: 'Active',
  OnLeave: 'On leave',
  Left: 'Left',
};

// Icons let status be understood without relying on colour alone.
export const WORKER_STATUS_ICON: Record<WorkerStatus, string> = {
  Active: '✔',
  OnLeave: '❚❚',
  Left: '✖',
};

export const WORKER_PHONE_PATTERN = /^\+?[0-9]{7,15}$/;

// Sort keys the API understands.
export const WORKER_SORT_KEYS = ['code', 'name', 'trade', 'joiningdate', 'status'];
export const WORKER_PAGE_SIZES = [10, 20, 50, 100];