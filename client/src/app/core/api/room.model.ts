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
  // Labs one student may keep open at the same time.
  labsEach: number;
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
  // Several open ports, which only the Kali of pwnlabs reaches.
  isMachine?: boolean;
  // One of its machines has root inside itself. Only teachers get it.
  needsRoot?: boolean;
  // The room talks to the AI model of the server.
  usesAi?: boolean;
  // Only teachers get it.
  resources?: RoomResources | null;
  // The name of the room in the store; null for a room the teacher made. Only teachers get it.
  storeSlug?: string | null;
  // When the teacher installed or made it, and its version. Only teachers get them.
  added?: string | null;
  version?: number | null;
  // How a teacher's own room was tested; null for the rooms of the server.
  verification?: 'NotTested' | 'Manual' | 'Automatic' | null;
  // The account the player is given inside the room; null when the room has none.
  startingAccount?: RoomAccount | null;
  // Students see only how many flags there are. In `flags` they then get the ones they found.
  hiddenFlags?: boolean;
  // The flags hidden in the room, in order.
  flags?: RoomFlag[];
}

// The AI model a teacher uses in a room of the store, and what they can change it to.
export interface RoomModels {
  // New labs of this teacher use it.
  current: string;
  // It answers through the API key of the teacher.
  withKey: boolean;
  // For another model than the tested one: if pwnlabs solved the room with it. Null when it did not try.
  passed: boolean | null;
  // False when Ollama does not answer, so nothing can be downloaded or tested.
  hasOllama: boolean;
  choices: ModelChoice[];
  // A model that is being tried, or that failed and waits for an answer.
  test: { model: string; withKey: boolean; status: 'Running' | 'Failed'; text: string; log: string | null } | null;
}

export interface ModelChoice {
  name: string;
  // The author of the room tested it with this one.
  isTested: boolean;
  // Through the API key of the teacher; isHere is then always true.
  withKey: boolean;
  isHere: boolean;
  // Null when nobody knows it before the download.
  sizeMb: number | null;
}
