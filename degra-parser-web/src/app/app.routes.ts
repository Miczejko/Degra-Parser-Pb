import { Routes } from '@angular/router';
import { ScheduleList } from './schedule-list/schedule-list';
import { ScheduleDetail } from './schedule-detail/schedule-detail';

export const routes: Routes = [
  { path: '', component: ScheduleList },
  { path: 'schedules/:id', component: ScheduleDetail },
  { path: '**', redirectTo: '' },
];