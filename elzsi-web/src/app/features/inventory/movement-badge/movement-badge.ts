import { Component, computed, input } from '@angular/core';
import { MOVEMENT_ICON, MOVEMENT_LABEL } from '../inventory.constants';
import { MovementType } from '../inventory.models';

@Component({
  selector: 'app-movement-badge',
  templateUrl: './movement-badge.html',
  styleUrl: './movement-badge.scss',
})
export class MovementBadge {
  readonly type = input.required<MovementType>();
  readonly label = computed(() => MOVEMENT_LABEL[this.type()]);
  readonly icon = computed(() => MOVEMENT_ICON[this.type()]);
}