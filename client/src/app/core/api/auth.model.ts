export interface RegisterRequest {
  username: string;
  email: string;
  password: string;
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
  canRegister: boolean;
}

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
}