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
  // Labs one student may keep open at the same time, and the rooms that count when everybody does.
  labsEach: number;
  heaviestRooms: HeaviestRoom[];
  // The most pwnlabs chooses by itself. No desktops at all when the second is 0.
  mostLabs: number;
  mostDesktops: number;
  // Null when pwnlabs chooses.
  labLimit: number | null;
  desktopLimit: number | null;
  use: { labs: number; desktops: number; memoryMb: number };
  // Null when there is no Ollama, or it does not answer.
  ai: ServerAi | null;
  // The other computer that runs the AI models; null while this one does.
  aiComputer: { address: string; host: string } | null;
}

// What answered at an address the owner tries.
export interface AiComputerFound {
  program: 'Ollama' | 'OpenAi';
  models: string[];
}

export interface HeaviestRoom {
  // Null for a room that another teacher made.
  title: string | null;
  memoryMb: number;
}

export interface ServerAi {
  models: ServerModel[];
  // Models that rooms use and that are not on the server.
  missing: string[];
}

export interface ServerModel {
  name: string;
  sizeMb: number;
  // Graphics memory, about.
  needsMb: number;
  // How many rooms use it.
  rooms: number;
}

export interface ServerSettings {
  memoryMb: number;
  labLimit: number | null;
  desktopLimit: number | null;
  labsEach: number;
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
