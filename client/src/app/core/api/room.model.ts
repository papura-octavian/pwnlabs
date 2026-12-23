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
  // How a teacher's own room was tested; null for the rooms of the server.
  verification?: 'NotTested' | 'Manual' | 'Automatic' | null;
  // The account the player is given inside the room; null when the room has none.
  startingAccount?: RoomAccount | null;
  // The flags hidden in the room, in order.
  flags?: RoomFlag[];
}
