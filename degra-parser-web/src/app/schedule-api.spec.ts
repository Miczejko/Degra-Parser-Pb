import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ScheduleApi } from './schedule-api';
import { ScheduleSummary } from './models';

describe('ScheduleApi', () => {
  let service: ScheduleApi;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ScheduleApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('getAll() sends GET /api/schedules and returns the list', () => {
    const body: ScheduleSummary[] = [
      {
        id: '1',
        title: 'ISI 1',
        studyMode: 'stacjonarne',
        program: 'INF1',
        semesterNumber: 1,
        isActive: true,
        syncedAt: '2026-11-28T10:00:00+00:00',
        checkedAt: '2026-11-29T10:00:00+00:00',
      },
    ];
    let result: ScheduleSummary[] | undefined;

    service.getAll().subscribe((r) => (result = r));

    const req = http.expectOne('/api/schedules');
    expect(req.request.method).toBe('GET');
    req.flush(body);
    expect(result).toEqual(body);
  });
});
