import { SiteReportAction, SiteReportStatus } from './site-report.models';

export const REPORT_STATUSES: SiteReportStatus[] = ['Draft', 'Submitted', 'Reviewed', 'Returned'];

export const REPORT_LABEL: Record<SiteReportStatus, string> = {
  Draft: 'Draft', Submitted: 'Submitted', Reviewed: 'Reviewed', Returned: 'Returned',
};

// Icons let status be understood without relying on colour alone.
export const REPORT_ICON: Record<SiteReportStatus, string> = {
  Draft: '✎', Submitted: '◔', Reviewed: '✔', Returned: '↩',
};

export const ACTION_LABEL: Record<SiteReportAction, string> = {
  Submitted: 'Submitted for review', Returned: 'Returned for changes', Reviewed: 'Reviewed',
};

// The same list as the API (SiteReportRules.cs).
export const WEATHER = ['Clear', 'Cloudy', 'Rain', 'Heavy rain', 'Storm', 'Hot', 'Fog'];