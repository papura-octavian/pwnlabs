export interface GroupSummary {
  id: string;
  name: string;
  classCode: string;
  studentCount: number;
}

export interface Student {
  id: string;
  fullName: string;
  username: string;
  hasChangedPassword: boolean;
  lastLoginAt: string | null;
}

export interface GroupDetail {
  id: string;
  name: string;
  classCode: string;
  students: Student[];
}

// The server sends a generated password once and keeps only its hash.
export interface StudentCredentials {
  id: string;
  fullName: string;
  username: string;
  password: string;
}
