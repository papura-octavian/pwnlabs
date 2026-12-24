export interface RegisterRequest {
  username: string;
  email: string;
  password: string;
  // The last part of an invitation link.
  invitation?: string;
}

export interface Invitation {
  // The link of a new installation, which creates its owner.
  isOwner: boolean;
  name: string | null;
  from: string | null;
}

export interface UserResponse {
  id: string;
  username: string;
  email: string;
  role: string;
  createdAt: string;
}

// GET /api/v1/users/me: read from the access token's claims.
export interface CurrentUser {
  id: string;
  username: string;
  email: string | null;
  role: string;
  fullName: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface StudentLoginRequest {
  classCode: string;
  username: string;
  password: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface AuthOptions {
  // Without an invitation.
  canRegister: boolean;
  // False on a new installation.
  hasOwner: boolean;
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
}