import { Component, inject} from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { DatePipe } from '@angular/common';
import { ScheduleApi } from '../schedule-api';
import { RouterLink } from '@angular/router';

@Component({
  imports: [DatePipe, RouterLink],
  selector: 'app-schedule-list',
  styleUrl: './schedule-list.scss',
  templateUrl: './schedule-list.html',
})
export class ScheduleList {
  private readonly scheduleApi = inject(ScheduleApi);
  protected readonly schedulesLite = toSignal(this.scheduleApi.getLite());
}
