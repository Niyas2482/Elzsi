import { ContractStatus, VariationStatus } from './subcontractor.models';

export const CONTRACT_STATUSES: ContractStatus[] = ['Draft', 'Active', 'Completed', 'Terminated'];

export const CONTRACT_LABEL: Record<ContractStatus, string> = {
  Draft: 'Draft', Active: 'Active', Completed: 'Completed', Terminated: 'Terminated',
};

// Icons let status be understood without relying on colour alone.
export const CONTRACT_ICON: Record<ContractStatus, string> = {
  Draft: '✎', Active: '▶', Completed: '✔', Terminated: '✖',
};

export const VARIATION_LABEL: Record<VariationStatus, string> = {
  Pending: 'Pending', Approved: 'Approved', Rejected: 'Rejected',
};

export const VARIATION_ICON: Record<VariationStatus, string> = {
  Pending: '◔', Approved: '✔', Rejected: '✖',
};

/** The words on the status buttons. */
export const STATUS_BUTTON: Record<ContractStatus, string> = {
  Draft: 'Back to draft', Active: 'Activate contract', Completed: 'Mark as completed', Terminated: 'Terminate contract',
};

export const PHONE_PATTERN = /^\+?[0-9]{7,15}$/;
export const GST_PATTERN = /^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$/i;
export const PAN_PATTERN = /^[A-Z]{5}[0-9]{4}[A-Z]$/i;