import { Room } from './room.model';

// A room the teacher made, or one from the store that is still being installed.
export interface MyRoom {
  slug: string;
  title: string;
  status: 'Ready' | 'Building' | 'Failed';
  verification: 'NotTested' | 'Manual' | 'Automatic';
  hasSolver: boolean;
  // There is a version of the room that can be started.
  usable: boolean;
  log: string;
  // Its name in the store; null for a room the teacher made.
  storeSlug: string | null;
  room: Room;
}
