import { Service } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ScheduleLite } from './models';

@Injectable({ providedIn: 'root' })
export class ScheduleApi {
    private readonly http = inject(HttpClient);

    getLite(): Observable<ScheduleLite[]> {
        return this.http.get<ScheduleLite[]>('/api/schedules/lite');
    }
}
