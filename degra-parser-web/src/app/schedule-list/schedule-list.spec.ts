import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ScheduleList } from './schedule-list';

describe('ScheduleList', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ScheduleList],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('shows a loading message until the data arrives', async () => {
    const fixture = TestBed.createComponent(ScheduleList);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Ładowanie');
    http.expectOne('/api/schedules/lite').flush([]);
  });

  it('renders a link to the details page for every schedule', async () => {
    const fixture = TestBed.createComponent(ScheduleList);
    await fixture.whenStable();

    http.expectOne('/api/schedules/lite').flush([
      { id: 'abc', title: 'ISI 1', updatedAt: '2026-11-28T10:00:00+00:00' },
      { id: 'def', title: 'ISI 5', updatedAt: '2026-11-27T10:00:00+00:00' },
    ]);
    await fixture.whenStable();

    const links = Array.from(
      (fixture.nativeElement as HTMLElement).querySelectorAll('a'),
    ) as HTMLAnchorElement[];
    expect(links.map((a) => a.textContent?.trim())).toEqual(['ISI 1', 'ISI 5']);
    expect(links[0].getAttribute('href')).toBe('/schedules/abc');
  });

  it('shows a message when there are no schedules', async () => {
    const fixture = TestBed.createComponent(ScheduleList);
    await fixture.whenStable();

    http.expectOne('/api/schedules/lite').flush([]);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Brak planów');
  });
});
