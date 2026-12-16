import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ScheduleApi } from './schedule-api';
import { ScheduleLite } from './models';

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

  it('getLite() sends GET /api/schedules/lite and returns the list', () => {
    const body: ScheduleLite[] = [
      { id: '1', title: 'ISI 1', updatedAt: '2026-11-28T10:00:00+00:00' },
    ];
    let result: ScheduleLite[] | undefined;

    service.getLite().subscribe((r) => (result = r));

    const req = http.expectOne('/api/schedules/lite');
    expect(req.request.method).toBe('GET');
    req.flush(body);
    expect(result).toEqual(body);
  });
});
