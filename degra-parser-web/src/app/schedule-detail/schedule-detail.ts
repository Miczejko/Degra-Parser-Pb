import { httpResource } from '@angular/common/http';
import { Component, computed, input } from '@angular/core';
import { DatePipe } from '@angular/common';
import { RouterLink } from '@angular/router';
import { Schedule } from '../models';
import { WEEKDAY_LABELS, WEEKDAYS } from '../weekdays';

@Component({
  selector: 'app-schedule-detail',
  imports: [DatePipe, RouterLink],
  templateUrl: './schedule-detail.html',
  styleUrl: './schedule-detail.scss',
})
export class ScheduleDetail {
  readonly id = input.required<string>();

  protected readonly schedule = httpResource<Schedule>(() => `/api/schedules/${this.id()}`);

  protected readonly byDay = computed(() => {
    const entries = this.schedule.value()?.data.entries ?? [];
    return WEEKDAYS
      .map(day => ({
        day,
        label: WEEKDAY_LABELS[day],
        entries: entries
          .filter(e => e.day === day)
          .sort((a, b) => a.start.localeCompare(b.start)),
      }))
      .filter(d => d.entries.length > 0);
  });
}