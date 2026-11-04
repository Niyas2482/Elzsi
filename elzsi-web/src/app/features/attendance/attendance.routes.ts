import { Routes } from '@angular/router';
import { unsavedChangesGuard } from '../../core/guards/unsaved-changes.guard';

const daySheet = () => import('./day-sheet-page/day-sheet-page').then((m) => m.DaySheetPage);
const records = () => import('./records-page/records-page').then((m) => m.RecordsPage);
const detail = () => import('./record-detail-page/record-detail-page').then((m) => m.RecordDetailPage);
const summary = () => import('./summary-page/summary-page').then((m) => m.SummaryPage);

export const ATTENDANCE_ROUTES: Routes = [
  { path: '', canDeactivate: [unsavedChangesGuard], loadComponent: daySheet },
  { path: 'records', loadComponent: records },
  { path: 'records/:id', loadComponent: detail },
  { path: 'summary', loadComponent: summary },
];