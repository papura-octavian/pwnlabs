export interface RoomAccount {
  username: string;
  password: string;
}

export interface Room {
  slug: string;
  title: string;
  description: string;
  category: string;
  difficulty: string;
  points: number;
  // The account the player is given inside the room; null when the room has none.
  startingAccount?: RoomAccount | null;
}
