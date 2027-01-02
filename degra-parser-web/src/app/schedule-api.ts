import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ScheduleSummary } from './models';

@Injectable({ providedIn: 'root' })
export class ScheduleApi {
    private readonly http = inject(HttpClient);

    getAll(): Observable<ScheduleSummary[]> {
        return this.http.get<ScheduleSummary[]>('/api/schedules');
    }
}
