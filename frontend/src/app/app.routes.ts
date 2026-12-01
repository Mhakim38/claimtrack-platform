import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { roleGuard } from './core/role.guard';
import { SessionService, homeFor } from './core/session.service';
import { SignIn } from './sign-in/sign-in';

/** Signed in → that role's home page; otherwise the picker. */
const home = () => {
  const user = inject(SessionService).user();
  return user ? homeFor(user.role) : '/sign-in';
};

export const routes: Routes = [
  { path: 'sign-in', component: SignIn, title: 'Sign in · ClaimTrack' },
  { path: '', pathMatch: 'full', redirectTo: home },
  { path: '**', redirectTo: home },
];
