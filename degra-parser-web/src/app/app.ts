import { Component, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { ScheduleList } from './schedule-list/schedule-list';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly title = signal('degra-parser-web');
}
