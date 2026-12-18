export interface Lab {
  id: string;
  url: string;
  status: string;
  roomSlug: string;
  roomTitle: string;
  createdAt: string;
  expiresAt: string;
}

export interface SubmitFlagResponse {
  correct: boolean;
}
