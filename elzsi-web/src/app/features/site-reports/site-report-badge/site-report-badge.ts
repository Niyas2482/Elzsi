import { Component, computed, input } from '@angular/core';
import { REPORT_ICON, REPORT_LABEL } from '../site-report.constants';
import { SiteReportStatus } from '../site-report.models';

@Component({
  selector: 'app-site-report-badge',
  templateUrl: './site-report-badge.html',
  styleUrl: './site-report-badge.scss',
})
export class SiteReportBadge {
  readonly status = input.required<SiteReportStatus>();
  readonly label = computed(() => REPORT_LABEL[this.status()]);
  readonly icon = computed(() => REPORT_ICON[this.status()]);
}