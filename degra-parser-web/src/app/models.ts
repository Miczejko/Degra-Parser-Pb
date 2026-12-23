import { Weekday } from './weekdays';

export interface ScheduleLite {
    id: string;
    title: string;
    updatedAt: string;
}

export interface Schedule {
  id: string;
  title: string;
  updatedAt: string;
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