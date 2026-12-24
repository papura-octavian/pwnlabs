export interface GraphicsCard {
  name: string;
  memoryMb: number;
}

// Everything on the Server page, except the teachers.
export interface ServerDetails {
  isOwner: boolean;
  ownerName: string | null;
  // What Docker can give to the labs; the computer can have more.
  totalMemoryMb: number;
  computerMemoryMb: number;
  processors: number;
  card: GraphicsCard | null;
  // Null when the server cannot find it out.
  freeDiskMb: number | null;
  minFreeDiskMb: number;
  // The part of the memory the labs may use.
  memoryMb: number;
  // What one student needs in the heaviest room, and what a Kali desktop needs next to it.
  studentMb: number;
  desktopMb: number;
  // The most pwnlabs chooses by itself. No desktops at all when the second is 0.
  mostLabs: number;
  mostDesktops: number;
  // Null when pwnlabs chooses.
  labLimit: number | null;
  desktopLimit: number | null;
  use: { labs: number; desktops: number; memoryMb: number };
  // Null when there is no Ollama, or it does not answer.
  ai: ServerAi | null;
}

export interface ServerAi {
  // The model of the rooms with an AI in them, and how many rooms those are.
  model: string;
  rooms: number;
  models: ServerModel[];
}

export interface ServerModel {
  name: string;
  sizeMb: number;
  // Graphics memory, about.
  needsMb: number;
  isUsed: boolean;
}

export interface ServerSettings {
  memoryMb: number;
  labLimit: number | null;
  desktopLimit: number | null;
}

export interface TeacherAccount {
  id: string;
  name: string;
  email: string | null;
  isOwner: boolean;
  lastLoginAt: string | null;
  isClosed: boolean;
}

export interface PendingInvitation {
  id: string;
  name: string;
  expiresAt: string;
}

export interface TeacherAccounts {
  teachers: TeacherAccount[];
  invitations: PendingInvitation[];
}

export interface NewInvitation extends PendingInvitation {
  // The last part of the link. The server cannot show it again.
  token: string;
}
