import { Room, RoomProgress } from './room.model';

export type SessionStatus = 'Draft' | 'Open' | 'Paused' | 'Closed';

export interface SessionSummary {
  id: string;
  name: string;
  groupId: string;
  groupName: string;
  status: SessionStatus;
  isExam: boolean;
  durationMinutes: number;
  roomCount: number;
  createdAt: string;
  openedAt: string | null;
  endsAt: string | null;
  closedAt: string | null;
  studentCount: number;
  // How many students solved each room, in the order of the rooms.
  solved: number[];
}

export interface SessionRequest {
  groupId: string;
  name: string;
  durationMinutes: number;
  isExam: boolean;
  hasDesktop: boolean;
  rooms: string[];
}

export interface Hint {
  text: string;
  sentAt: string;
}

// A message at the moment the teacher sends it, from the live connection.
export interface TeacherMessage {
  id: string;
  sessionName: string;
  text: string;
}

export interface BoardRoom {
  slug: string;
  title: string;
  difficulty: string;
  points: number;
  needsKali: boolean;
  // The titles of the flags, in order.
  flags: string[];
}

// `found` holds the flags found in each room, in the order of the rooms.
export interface BoardRow {
  studentId: string;
  name: string;
  points: number;
  found: number[];
}

// One flag on the timeline; `room` and `flag` are positions in the rooms of the board and their flags.
export interface FoundFlag {
  room: number;
  flag: number;
  at: string;
}

// One lab from its start to its stop; endedAt is null while it runs.
export interface RoomVisit {
  room: number;
  startedAt: string;
  endedAt: string | null;
  wrongAt: string[];
  // Flags that belong to another student.
  copied: { at: string; from: string }[];
}

export interface StudentState {
  studentId: string;
  runningRoom: string | null;
  lastActivityAt: string | null;
  isIdle: boolean;
  wrongFlags: number;
  // Names of the students whose flags this student sent.
  flagsFrom: string[];
  extraMinutes: number;
  // When the student started a first lab.
  startedAt: string | null;
  found: FoundFlag[];
  // Set once the room of the running lab is solved: such a lab stops early.
  labStopsAt: string | null;
  // The student has Kali running, and the teacher can watch it.
  hasScreen: boolean;
  // Every lab the student started, the oldest first.
  visits: RoomVisit[];
  // In an exam: when the student signed in while another device was signed in.
  otherDevicesAt: string[];
  // The labs that run now, the one that stops first at the start.
  labs: RunningLab[];
}

export interface RunningLab {
  id: string;
  room: number;
  stopsAt: string;
  // What one press of "Add time" gives it. 0: it already runs until the session ends.
  canGetMinutes: number;
  // The room is solved, so the lab stops soon.
  stopsEarly: boolean;
}

export interface SessionBoard {
  session: SessionSummary;
  pausedAt: string | null;
  closedAt: string | null;
  rooms: BoardRoom[];
  rows: BoardRow[];
  students: StudentState[];
  hints: Hint[];
  // What one press of "Add time" gives a lab; 0 when the server does not offer it.
  labExtendMinutes: number;
}

export interface LogEntry {
  at: string;
  type: 'LabStarted' | 'LabStopped' | 'WrongFlag' | 'FlagFound' | 'RoomCompleted' | 'ForeignFlag' | 'DesktopStarted' | 'ScreenWatched'
    | 'OtherDevice' | 'TimeAdded';
  room: string | null;
  detail: string | null;
}

export interface ServerCheck {
  studentCount: number;
  hasDesktop: boolean;
  // How many of the students can work at the same time.
  fits: number;
  neededMb: number;
  // What all the labs of the server may use.
  memoryMb: number;
  // What stops the others; null when everybody fits.
  limit: 'Memory' | 'Labs' | 'Desktops' | null;
  // For labs and desktops: how many the server allows at the same time.
  limitCount: number;
  fitsWithoutKali: boolean;
  // What neededMb is made of: every student with the heaviest rooms open, as many as they may, and Kali.
  worst: { rooms: string[]; labsMb: number; desktopsMb: number };
  // The classes at work now, of this teacher or of others. Null when there is none.
  others: OtherClasses | null;
  missingRooms: string[];
  // Null when no room of the session has an AI in it.
  ai: SessionAi | null;
}

export interface OtherClasses {
  count: number;
  neededMb: number;
  // When the whole class fits, if it only has to wait for the others.
  fitsAfter: string | null;
}

export interface SessionAi {
  // False when Ollama, which runs the models, does not answer.
  hasOllama: boolean;
  models: SessionModel[];
  // The graphics memory all of them need together.
  neededMb: number;
  // Null without a graphics card that is known.
  cardMb: number | null;
  // Another computer runs them.
  isElsewhere?: boolean;
  // The rooms that answer through the API key of the teacher; null when none does. They are not in models.
  key?: SessionAiKey | null;
}

export interface SessionAiKey {
  // False when the key was removed or cannot be read any more.
  works: boolean;
  models: string[];
  // Their titles.
  rooms: string[];
  // The most AI answers one student gets in this session.
  answersEach: number;
}

export interface SessionModel {
  name: string;
  isHere: boolean;
  neededMb: number | null;
  // The rooms of this session that use it; none when only another class does.
  rooms: string[];
}

export interface StudentRoom {
  slug: string;
  title: string;
  category: string;
  difficulty: string;
  points: number;
  foundFlags: number;
  totalFlags: number;
  needsKali: boolean;
  // The student started a lab here at least once.
  tried: boolean;
}

export interface StudentSession {
  id: string;
  name: string;
  status: SessionStatus;
  isExam: boolean;
  hasDesktop: boolean;
  endsAt: string | null;
  pausedAt: string | null;
  closedAt: string | null;
  rooms: StudentRoom[];
  hints: Hint[];
  // Null during an exam.
  leaderboard: BoardRow[] | null;
}

export interface StudentSessionRoom {
  sessionId: string;
  sessionName: string;
  status: SessionStatus;
  hasDesktop: boolean;
  room: Room;
  progress: RoomProgress;
  // What this student got in the session, for a room that answers through a key. Null when nothing is counted.
  aiAnswers: AiAnswers | null;
}

export interface AiAnswers {
  used: number;
  limit: number;
}
