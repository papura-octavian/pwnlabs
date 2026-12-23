export interface Lab {
  id: string;
  url: string;
  status: string;
  roomSlug: string;
  roomTitle: string;
  sessionId?: string | null;
  createdAt: string;
  expiresAt: string;
}

export interface SubmitFlagResponse {
  correct: boolean;
  // The flag the submission matched (null when wrong).
  flagKey?: string | null;
  flagTitle?: string | null;
  // The user had already found this flag before.
  alreadyFound?: boolean;
  // Progress in the room after this submission.
  foundCount?: number;
  totalCount?: number;
  roomCompleted?: boolean;
  // When the lab now stops, if this flag completed the room.
  labExpiresAt?: string | null;
}
