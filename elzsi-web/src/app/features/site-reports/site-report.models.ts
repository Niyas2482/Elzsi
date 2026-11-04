export type SiteReportStatus = 'Draft' | 'Submitted' | 'Reviewed' | 'Returned';
export type SiteReportAction = 'Submitted' | 'Returned' | 'Reviewed';

export interface SiteReportDto {
  id: number;
  projectId: number;
  projectCode: string;
  projectName: string;
  projectCompleted: boolean;
  reportDate: string;
  weatherCondition: string | null;
  workCompleted: string;
  workforceCount: number;
  delays: string | null;
  safetyIssues: string | null;
  nextDayPlan: string | null;
  status: SiteReportStatus;
  createdById: number;
  createdByName: string | null;
  createdAt: string;
  updatedAt: string | null;
  submittedAt: string | null;
  reviewedByName: string | null;
  reviewedAt: string | null;
  reviewNote: string | null;
  rowVersion: string;
  isMine: boolean;
  canEdit: boolean;
  canSubmit: boolean;
  canDiscard: boolean;
  canReview: boolean;
}

export interface SiteReportEventDto {
  id: number;
  action: SiteReportAction;
  actorName: string | null;
  actionAt: string;
  note: string | null;
}

export interface SiteReportBody {
  weatherCondition: string | null;
  workCompleted: string;
  workforceCount: number;
  delays: string | null;
  safetyIssues: string | null;
  nextDayPlan: string | null;
}

export interface CreateSiteReportBody extends SiteReportBody {
  projectId: number;
  reportDate: string;
}

export interface UpdateSiteReportBody extends SiteReportBody {
  rowVersion: string;
}

export interface WorkforceSuggestion {
  projectId: number;
  date: string;
  assignedWorkers: number;
  markedWorkers: number;
  workersOnSite: number;
}