import { Injectable, computed, signal } from '@angular/core';
import { Role, User } from './api.models';

// sessionStorage (not localStorage) so a claimant tab and an officer tab can run side by side.
const STORAGE_KEY = 'claimtrack.user';

/** The development sign-in: who the browser tab is acting as. There is no password. */
@Injectable({ providedIn: 'root' })
export class SessionService {
  readonly user = signal<User | null>(read());
  readonly role = computed(() => this.user()?.role ?? null);

  signIn(user: User): void {
    sessionStorage.setItem(STORAGE_KEY, JSON.stringify(user));
    this.user.set(user);
  }

  signOut(): void {
    sessionStorage.removeItem(STORAGE_KEY);
    this.user.set(null);
  }
}

/** Where each role lands after sign-in. */
export function homeFor(role: Role): string {
  switch (role) {
    case 'Claimant':
      return '/my/claims';
    case 'Officer':
      return '/staff/queue';
    case 'Manager':
      return '/staff/dashboard';
  }
}

function read(): User | null {
  try {
    const raw = sessionStorage.getItem(STORAGE_KEY);
    return raw ? (JSON.parse(raw) as User) : null;
  } catch {
    return null;
  }
}
