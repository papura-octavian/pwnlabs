export interface RoomAccount {
  username: string;
  password: string;
}

// One flag hidden in a room: a title and a subtle hint, never its value.
export interface RoomFlag {
  key: string;
  title: string;
  hint: string;
}

// The current user's progress in one room (kept across labs).
export interface RoomProgress {
  // Keys of the flags already found.
  foundFlags: string[];
  totalFlags: number;
  completed: boolean;
}

// What one lab of a room takes from the server.
export interface RoomResources {
  // Measured; null when nobody measured this room.
  memoryMb: number | null;
  maxMemoryMb: number;
  maxCpu: number;
}

// The machine the labs run on.
export interface Server {
  // What the labs and the desktops may use, not all it has.
  memoryMb: number;
  // Labs at the same time.
  labLimit: number;
  // Kali desktops at the same time.
  desktopLimit: number;
  desktopMemoryMb: number;
  desktopMaxMemoryMb: number;
}

export interface Room {
  slug: string;
  title: string;
  description: string;
  category: string;
  // What the room is about, for example "SQL injection". Only teachers get it.
  topic?: string | null;
  difficulty: string;
  points: number;
  // 2 for a duel.
  players?: number;
  // False when a browser is enough.
  needsKali?: boolean;
  // The room talks to the AI model of the server.
  usesAi?: boolean;
  // Only teachers get it.
  resources?: RoomResources | null;
  // The name of the room in the store; null for a room the teacher made. Only teachers get it.
  storeSlug?: string | null;
  // How a teacher's own room was tested; null for the rooms of the server.
  verification?: 'NotTested' | 'Manual' | 'Automatic' | null;
  // The account the player is given inside the room; null when the room has none.
  startingAccount?: RoomAccount | null;
  // The flags hidden in the room, in order.
  flags?: RoomFlag[];
}
