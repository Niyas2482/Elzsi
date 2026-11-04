export type ContractStatus = 'Draft' | 'Active' | 'Completed' | 'Terminated';
export type VariationStatus = 'Pending' | 'Approved' | 'Rejected';

export interface SubcontractorDto {
  id: number;
  name: string;
  contactPerson: string | null;
  phone: string | null;
  email: string | null;
  gstNumber: string | null;
  panNumber: string | null;
  address: string | null;
  isActive: boolean;
  openContracts: number;
}

export interface SaveSubcontractorBody {
  name: string;
  contactPerson: string | null;
  phone: string | null;
  email: string | null;
  gstNumber: string | null;
  panNumber: string | null;
  address: string | null;
}

export interface ContractDto {
  id: number;
  contractNumber: string;
  projectId: number;
  projectCode: string;
  projectName: string;
  projectCompleted: boolean;
  subcontractorId: number;
  subcontractorName: string;
  scope: string;
  contractValue: number;
  approvedVariations: number;
  pendingVariations: number;
  currentValue: number;
  retentionPercent: number;
  startDate: string;
  endDate: string;
  completionPercent: number;
  status: ContractStatus;
  isOverdue: boolean;
  createdAt: string;
  rowVersion: string;
  canEdit: boolean;
  canUpdateProgress: boolean;
  canProposeVariation: boolean;
  allowedNext: ContractStatus[];
}

export interface VariationDto {
  id: number;
  variationNumber: number;
  description: string;
  amount: number;
  status: VariationStatus;
  requestedByName: string | null;
  createdAt: string;
  decidedByName: string | null;
  decidedAt: string | null;
  decisionNote: string | null;
  canDecide: boolean;
  rowVersion: string;
}

export interface ContractBody {
  scope: string;
  contractValue: number;
  retentionPercent: number;
  startDate: string;
  endDate: string;
}

export interface CreateContractBody extends ContractBody {
  projectId: number;
  subcontractorId: number;
}

export interface UpdateContractBody extends ContractBody {
  rowVersion: string;
}