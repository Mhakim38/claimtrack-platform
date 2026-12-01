import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Problem, User } from '../core/api.models';
import { toProblem } from '../core/problem';
import { SessionService, homeFor } from '../core/session.service';
import { State } from '../shared/state';

/** Development-only "sign in as" picker. There is no password; the API trusts X-User-Id. */
@Component({
  selector: 'ct-sign-in',
  imports: [State],
  templateUrl: './sign-in.html',
  styleUrl: './sign-in.css',
})
export class SignIn implements OnInit {
  private api = inject(ApiService);
  private session = inject(SessionService);
  private router = inject(Router);

  protected readonly users = signal<User[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<Problem | null>(null);
  protected readonly claimants = computed(() => this.users().filter((u) => u.role === 'Claimant'));
  protected readonly staff = computed(() => this.users().filter((u) => u.role !== 'Claimant'));

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.api.users().subscribe({
      next: (users) => {
        this.users.set(users);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(toProblem(err));
        this.loading.set(false);
      },
    });
  }

  choose(user: User): void {
    this.session.signIn(user);
    this.router.navigateByUrl(homeFor(user.role));
  }
}
