import { Component, computed, input } from '@angular/core';
import { CONTRACT_ICON, CONTRACT_LABEL, VARIATION_ICON, VARIATION_LABEL } from '../subcontractor.constants';
import { ContractStatus, VariationStatus } from '../subcontractor.models';

@Component({
  selector: 'app-contract-badge',
  templateUrl: './contract-badge.html',
  styleUrl: './contract-badge.scss',
})
export class ContractBadge {
  readonly kind = input.required<'contract' | 'variation'>();
  readonly value = input.required<string>();

  readonly label = computed(() =>
    this.kind() === 'contract'
      ? CONTRACT_LABEL[this.value() as ContractStatus]
      : VARIATION_LABEL[this.value() as VariationStatus],
  );
  readonly icon = computed(() =>
    this.kind() === 'contract'
      ? CONTRACT_ICON[this.value() as ContractStatus]
      : VARIATION_ICON[this.value() as VariationStatus],
  );
}