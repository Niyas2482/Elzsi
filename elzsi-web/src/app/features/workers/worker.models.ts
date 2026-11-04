export type WageType = 'Daily' | 'Hourly' | 'Monthly' | 'PieceRate';
export type WorkerStatus = 'Active' | 'OnLeave' | 'Left';

export interface WorkerProject {
  projectId: number;
  projectCode: string;
  projectName: string;
}

export interface WorkerDto {
  id: number;
  workerCode: string;
  fullName: string;
  phone: string | null;
  tradeId: number;
  tradeName: string;
  wageType: WageType;
  wageRate: number;
  joiningDate: string;
  leavingDate: string | null;
  status: WorkerStatus;
  currentProjects: WorkerProject[];
  rowVersion: string;
}

export interface WorkerBody {
  fullName: string;
  phone: string | null;
  tradeId: number;
  wageType: WageType;
  wageRate: number;
  joiningDate: string;
}

export interface CreateWorkerBody extends WorkerBody {
  projectId: number | null;
}

export interface UpdateWorkerBody extends WorkerBody {
  rowVersion: string;
}

export interface AssignmentDto {
  id: number;
  projectId: number;
  projectCode: string;
  projectName: string;
  fromDate: string;
  toDate: string | null;
  isCurrent: boolean;
}

export interface WorkerListQuery {
  page: number;
  pageSize: number;
  search: string;
  status: WorkerStatus | '';
  tradeId: number | null;
  projectId: number | null;
  sortBy: string;
  sortDir: 'asc' | 'desc';
}