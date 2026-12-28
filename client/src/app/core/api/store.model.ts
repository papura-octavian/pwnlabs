import { Room } from './room.model';

// One room of the store. The slug is its name there, the same for all its versions.
export interface StoreRoom extends Room {
  author: string;
  version: number;
  hasImage: boolean;
  // When it came into the store; null when the store does not say.
  added?: string | null;
  state: 'Available' | 'Installing' | 'Installed' | 'Update' | 'Failed';
  // The room of this teacher, when it can be opened.
  roomSlug: string | null;
  // Why installing it failed.
  log?: string | null;
}

export interface StoreFlag {
  title: string;
  hint: string;
}

// A machine of a room next to its main one.
export interface StoreMachine {
  name: string;
  // The machine that reaches it; null when that is the main one.
  behind: string | null;
  memoryMb: number | null;
}

// What a room with an AI in it needs on this server.
export interface StoreRoomAi {
  // The one it was tested with.
  model: string;
  // False when Ollama, the program that runs the models, does not answer.
  hasOllama: boolean;
  isHere: boolean;
  // Null when nobody knows it before the download.
  sizeMb: number | null;
  // Another computer runs the models, so this one cannot be downloaded from here.
  isElsewhere?: boolean;
}

export type StoreRoomDetail = Omit<StoreRoom, 'flags'> & { flags: StoreFlag[]; machines: StoreMachine[]; ai: StoreRoomAi | null };

export interface StoreList {
  // Null when the list was never read.
  checkedAt: string | null;
  // The store does not answer, so this is the last list.
  offline: boolean;
  rooms: StoreRoom[];
}

export interface InstallResult {
  slug: string;
  // Null when the room is installed or on its way.
  error: string | null;
}

export const storeImage = (room: { slug: string; version: number }) => `/api/v1/store/${room.slug}/image?v=${room.version}`;
