import { RoomModels } from './room.model';

// Where the AI answers of a teacher's rooms come from.
export interface TeacherAi {
  // Students in the largest group, to show what a limit means. 0 without students.
  largestClass: number;
  key: SavedAiKey | null;
  rooms: TeacherAiRoom[];
}

export interface SavedAiKey {
  address: string;
  host: string;
  // The last characters of the key. The server never sends more of it.
  ending: string;
  // False when the server cannot read it any more, so it has to be put in again.
  works: boolean;
  model: string;
  answersEach: number;
  // In the last 30 days.
  answersLately: number;
}

export interface TeacherAiRoom {
  slug: string;
  title: string;
  // New labs use it.
  model: string;
  withKey: boolean;
  passed: boolean | null;
  test: RoomModels['test'];
}

export interface AiKey {
  address: string;
  // Null for the saved one.
  key: string | null;
}

export interface NewAiKey extends AiKey {
  model: string;
  answersEach: number;
  testRooms: boolean;
}
