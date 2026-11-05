import { Component, computed, input } from '@angular/core';
import { BILL_META } from '../finance.constants';
import { BillStatus } from '../finance.models';

@Component({ selector: 'app-bill-badge', templateUrl: './bill-badge.html', styleUrl: './bill-badge.scss' })
export class BillBadge {
  readonly status = input.required<BillStatus>();
  readonly meta   = computed(() => BILL_META[this.status()]);
}