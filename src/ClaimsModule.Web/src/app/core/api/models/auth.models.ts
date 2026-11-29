export type UserRole = 'Handler' | 'Supervisor' | 'Manager';

export interface MockUser {
  username: string;
  userId: string;
  displayName: string;
  role: UserRole;
  organisationId: string;
}

export interface MockLoginResponse {
  accessToken: string;
  expiresAt: string;
  user: MockUser;
}

export interface DirectoryUser {
  userId: string;
  displayName: string;
  role: UserRole;
}
