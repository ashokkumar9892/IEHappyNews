import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { TrackingService } from './core/site.service';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  template: '<router-outlet />'
})
export class App {
  constructor() {
    inject(TrackingService).start();
  }
}
