export type ProjectStatus = 'Planning' | 'InProgress' | 'OnHold' | 'Delayed' | 'Completed';

export interface ProjectDto {
  id: number;
  projectCode: string;
  projectName: string;
  clientId: number;
  clientName: string;
  siteAddress: string;
  city: string;
  category: string;
  managerId: number;
  managerName: string;
  startDate: string;
  endDate: string;
  approvedBudget: number;
  status: ProjectStatus;
  description: string | null;
  createdAt: string;
  rowVersion: string;
}

export interface ProjectMember {
  userId: number;
  fullName: string;
  email: string;
  isManager: boolean;
  assignedAt: string;
}

export interface ProjectBody {
  projectName: string;
  clientId: number;
  siteAddress: string;
  city: string;
  category: string;
  managerId: number;
  startDate: string;
  endDate: string;
  approvedBudget: number;
  description: string | null;
}

export interface CreateProjectBody extends ProjectBody {
  projectCode: string;
}

export interface UpdateProjectBody extends ProjectBody {
  rowVersion: string;
}

export interface ProjectListQuery {
  page: number;
  pageSize: number;
  search: string;
  status: ProjectStatus | '';
  sortBy: string;
  sortDir: 'asc' | 'desc';
}