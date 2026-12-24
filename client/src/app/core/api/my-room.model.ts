// A room the teacher made or installed from the store.
export interface MyRoom {
  slug: string;
  title: string;
  status: 'Ready' | 'Building' | 'Failed';
  verification: 'NotTested' | 'Manual' | 'Automatic';
  hasSolver: boolean;
  // There is a version of the room that can be started.
  usable: boolean;
  log: string;
}

export interface StoreRoom {
  slug: string;
  title: string;
  description: string;
  category: string;
  difficulty: string;
  points: number;
  topic?: string | null;
  needsKali?: boolean;
  usesAi?: boolean;
  installed: boolean;
}
