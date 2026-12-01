import { Component, inject } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { SessionService } from './core/session.service';
import { AppShell } from './shared/app-shell';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, AppShell],
  template: `
    @if (session.user()) {
      <ct-app-shell><router-outlet /></ct-app-shell>
    } @else {
      <router-outlet />
    }
  `,
})
export class App {
  protected session = inject(SessionService);
}
