export interface Lab {
  id: string;
  url: string;
  status: string;
  roomSlug: string;
  roomTitle: string;
  sessionId?: string | null;
  sessionName?: string | null;
  needsKali?: boolean;
  // Several open ports, which only the Kali of pwnlabs reaches.
  isMachine?: boolean;
  // Kali in the browser can be opened now for this lab.
  hasDesktop?: boolean;
  // Only in the list of labs: the progress of the user in this room.
  foundFlags?: number;
  totalFlags?: number;
  createdAt: string;
  expiresAt: string;
  // Null when no time can be added: a duel, or a solved lab that stops soon.
  extension?: LabExtension | null;
}

// What the button "Add time" of a lab can do.
export interface LabExtension {
  // What the lab would get now. 0: it already runs until the session ends.
  minutes: number;
  // How many more times; null for a teacher who tries a room.
  left: number | null;
  // Now, or only in the last minutes.
  anyTime: boolean;
  windowMinutes: number;
  // The session ends before the full time is over.
  untilSessionEnds: boolean;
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
