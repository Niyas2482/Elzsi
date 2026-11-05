import { Component, computed, input } from '@angular/core';
import { INVOICE_META } from '../finance.constants';
import { InvoiceStatus } from '../finance.models';

@Component({ selector: 'app-invoice-badge', templateUrl: './invoice-badge.html', styleUrl: './invoice-badge.scss' })
export class InvoiceBadge {
  readonly status = input.required<InvoiceStatus>();
  readonly meta   = computed(() => INVOICE_META[this.status()]);
}