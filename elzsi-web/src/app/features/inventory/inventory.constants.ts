import { MovementType } from './inventory.models';

export const MOVEMENT_TYPES: MovementType[] = ['Receipt', 'Issue', 'Transfer', 'Return', 'Adjustment', 'StockCount', 'Reversal'];

export const MOVEMENT_LABEL: Record<MovementType, string> = {
  Receipt: 'Receipt', Issue: 'Issue', Transfer: 'Transfer', Return: 'Return',
  Adjustment: 'Adjustment', StockCount: 'Stock count', Reversal: 'Reversal',
};

// Icons let the type be understood without relying on colour alone.
export const MOVEMENT_ICON: Record<MovementType, string> = {
  Receipt: '+', Issue: '−', Transfer: '⇄', Return: '↩', Adjustment: '±', StockCount: '☰', Reversal: '↺',
};

export const MOVEMENT_HELP: Record<string, string> = {
  Receipt: 'Stock arrives from a supplier and goes into a store.',
  Issue: 'Stock is used up by a project. It leaves a store.',
  Transfer: 'Stock moves from one store to another, for example warehouse to site.',
  Return: 'Unused stock comes back into a store.',
  Adjustment: 'Fix a difference (damage, loss, surplus). A reason is required.',
};

export interface TypeRules {
  source: boolean;
  destination: boolean;
  sourceLabel: string;
  destinationLabel: string;
}

/** Which store fields each movement type needs. The same rules as the API (InventoryRules.cs). */
export function rulesFor(type: MovementType, direction: 'surplus' | 'shortage'): TypeRules {
  switch (type) {
    case 'Receipt': return { source: false, destination: true, sourceLabel: '', destinationLabel: 'Receive into' };
    case 'Issue': return { source: true, destination: false, sourceLabel: 'Issue from', destinationLabel: '' };
    case 'Transfer': return { source: true, destination: true, sourceLabel: 'From store', destinationLabel: 'To store' };
    case 'Return': return { source: false, destination: true, sourceLabel: '', destinationLabel: 'Return into' };
    case 'Adjustment':
      return direction === 'surplus'
        ? { source: false, destination: true, sourceLabel: '', destinationLabel: 'Add stock to' }
        : { source: true, destination: false, sourceLabel: 'Remove stock from', destinationLabel: '' };
    default: return { source: false, destination: false, sourceLabel: '', destinationLabel: '' };
  }
}

/** True when the value has no more decimals than the unit allows. */
export function scaleOk(value: number, places: number): boolean {
  const f = 10 ** places;
  return Math.abs(Math.round(value * f) / f - value) < 1e-9;
}

/** A fresh request key. Sending the same key again can never post a second movement. */
export function newKey(): string {
  if (typeof crypto !== 'undefined' && 'randomUUID' in crypto) return crypto.randomUUID();
  return 'xxxxxxxx-xxxx-4xxx-yxxx-xxxxxxxxxxxx'.replace(/[xy]/g, (c) => {
    const r = (Math.random() * 16) | 0;
    return (c === 'x' ? r : (r & 0x3) | 0x8).toString(16);
  });
}

export const WINDOW_DAYS = 7;