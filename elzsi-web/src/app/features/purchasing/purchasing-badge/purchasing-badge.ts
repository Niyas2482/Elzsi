import { Component, computed, input } from '@angular/core';
import { BADGE, BadgeKind } from '../purchasing.constants';

@Component({
  selector: 'app-purchasing-badge',
  templateUrl: './purchasing-badge.html',
  styleUrl: './purchasing-badge.scss',
})
export class PurchasingBadge {
  readonly kind = input.required<BadgeKind>();
  readonly value = input.required<string>();
  readonly meta = computed(() => BADGE[this.kind()][this.value()] ?? { label: this.value(), icon: '' });
}