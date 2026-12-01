import { Component, computed, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { SessionService } from '../core/session.service';

/**
 * Wordmark, role nav, who is signed in, and "Switch user".
 * Claimants get a bottom nav on phones (below 768px); staff get a top nav that wraps.
 */
@Component({
  selector: 'ct-app-shell',
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './app-shell.html',
  styleUrl: './app-shell.css',
  host: { '[class.claimant]': 'isClaimant()' },
})
export class AppShell {
  protected session = inject(SessionService);
  private router = inject(Router);
  protected readonly isClaimant = computed(() => this.session.role() === 'Claimant');

  protected readonly links = computed(() => {
    switch (this.session.role()) {
      case 'Claimant':
        return [
          { path: '/my/claims', label: 'My claims', exact: true },
          { path: '/my/claims/new', label: 'Report', exact: true },
          { path: '/my/notifications', label: 'Notifications', exact: true },
        ];
      case 'Officer':
        return [
          { path: '/staff/queue', label: 'Work queue', exact: false },
          { path: '/staff/dashboard', label: 'Dashboard', exact: false },
        ];
      case 'Manager':
        return [
          { path: '/staff/dashboard', label: 'Dashboard', exact: false },
          { path: '/staff/queue', label: 'Work queue', exact: false },
        ];
      default:
        return [];
    }
  });

  switchUser(): void {
    this.session.signOut();
    this.router.navigate(['/sign-in']);
  }
}
