import { Component, computed, input } from '@angular/core';
import { STATUS_META } from '../finance.constants';
import { ExpenseStatus } from '../finance.models';

@Component({
  selector: 'app-finance-badge',
  templateUrl: './finance-badge.html',
  styleUrl: './finance-badge.scss',
})
export class FinanceBadge {
  readonly status = input.required<ExpenseStatus>();
  readonly meta = computed(() => STATUS_META[this.status()]);
}