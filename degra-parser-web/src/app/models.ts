import { Weekday } from './weekdays';

/** A schedule on the list (`GET /api/schedules`), without the parsed data. */
export interface ScheduleSummary {
  id: string;
  title: string;
  studyMode: string;
  program: string;
  semesterNumber: number;
  /** False once the PDF is no longer listed on degra. */
  isActive: boolean;
  /** When the content last changed. */
  syncedAt: string | null;
  /** When the content was last confirmed to be current, also if nothing changed. */
  checkedAt: string | null;
}

/** A single schedule (`GET /api/schedules/{id}`). */
export interface Schedule extends ScheduleSummary {
  sourceUrl: string;
  data: ParsedSchedule;
}

export interface ParsedSchedule {
  title: string | null;
  updatedAt: string | null;
  entries: ClassEntry[];
  warnings: string[];
  // timeSlots and groups will be added when needed
}

export interface ClassEntry {
  day: Weekday;
  start: string;
  end: string;
  subject: string;
  subjectShort: string | null;
  type: string;
  room: string | null;
  teacher: string | null;
  group: string | null;
  weekPattern: WeekPattern;
}

/** Weeks a class takes place in: every week, or only in week I / week II (triangles in the PDF). */
export type WeekPattern = 'Every' | 'WeekI' | 'WeekII';