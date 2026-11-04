export type Panel = 'Admin' | 'Manager';

export interface UserInfo {
  id: number;
  fullName: string;
  email: string;
  organizationId: number;
  organizationName: string;
}

export interface AssignedProject {
  id: number;
  projectCode: string;
  projectName: string;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface LoginResponse {
  accessToken: string;
  expiresAtUtc: string;
  user: UserInfo;
  roles: string[];
  permissions: string[];
  assignedProjects: AssignedProject[] | null;
}