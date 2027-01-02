import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ScheduleDetail } from './schedule-detail';
import { ClassEntry, Schedule } from '../models';
import { Weekday } from '../weekdays';

function entry(day: Weekday, start: string, subject: string): ClassEntry {
  return {
    day,
    start,
    end: '23:59',
    subject,
    subjectShort: null,
    type: 'Wykład',
    room: null,
    teacher: null,
    group: null,
    weekPattern: 'Every',
  };
}

const schedule: Schedule = {
  id: 'abc',
  title: 'ISI 1',
  studyMode: 'stacjonarne',
  program: 'INF1',
  semesterNumber: 1,
  isActive: true,
  syncedAt: '2026-11-28T10:00:00+00:00',
  checkedAt: '2026-11-29T10:00:00+00:00',
  sourceUrl: 'https://example.com/isi1.pdf',
  data: {
    title: 'ISI 1',
    updatedAt: null,
    warnings: [],
    entries: [
      entry('Tuesday', '10:15', 'Fizyka'),
      entry('Monday', '12:00', 'Algebra'),
      entry('Monday', '08:30', 'Analiza'),
    ],
  },
};

describe('ScheduleDetail', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ScheduleDetail],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('requests the schedule with the id taken from the input', async () => {
    const fixture = TestBed.createComponent(ScheduleDetail);
    fixture.componentRef.setInput('id', 'abc');
    fixture.detectChanges(); // starts the request

    const req = http.expectOne('/api/schedules/abc');
    expect(req.request.method).toBe('GET');
    req.flush(schedule);
  });

  it('groups entries by day in week order, shows Polish day names and sorts by start time', async () => {
    const fixture = TestBed.createComponent(ScheduleDetail);
    fixture.componentRef.setInput('id', 'abc');
    fixture.detectChanges(); // starts the request
    http.expectOne('/api/schedules/abc').flush(schedule);
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('h2')?.textContent).toContain('ISI 1');
    expect(Array.from(el.querySelectorAll('h3')).map((h) => h.textContent?.trim())).toEqual([
      'Poniedziałek',
      'Wtorek',
    ]);
    const subjects = Array.from(el.querySelectorAll('tbody tr')).map(
      (tr) => tr.querySelectorAll('td')[1].textContent?.trim(),
    );
    expect(subjects).toEqual(['Analiza', 'Algebra', 'Fizyka']);
  });

  it('shows an error message when the request fails', async () => {
    const fixture = TestBed.createComponent(ScheduleDetail);
    fixture.componentRef.setInput('id', 'missing');
    fixture.detectChanges(); // starts the request
    http.expectOne('/api/schedules/missing').flush('nope', { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Nie udało się');
  });
});
