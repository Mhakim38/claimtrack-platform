import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { roleGuard } from './core/role.guard';
import { SessionService, homeFor } from './core/session.service';
import { SignIn } from './sign-in/sign-in';
import { ClaimDetail } from './claimant/claim-detail';
import { MyClaims } from './claimant/my-claims';
import { Notifications } from './claimant/notifications';
import { Report } from './claimant/report';
import { Assessment } from './staff/assessment';
import { Dashboard } from './staff/dashboard';
import { Queue } from './staff/queue';

/** Signed in → that role's home page; otherwise the picker. */
const home = () => {
  const user = inject(SessionService).user();
  return user ? homeFor(user.role) : '/sign-in';
};

export const routes: Routes = [
  { path: 'sign-in', component: SignIn, title: 'Sign in · ClaimTrack' },
  {
    path: 'my',
    canActivate: [roleGuard('Claimant')],
    children: [
      { path: 'claims', component: MyClaims, title: 'My claims · ClaimTrack' },
      { path: 'claims/new', component: Report, title: 'Report an incident · ClaimTrack' },
      { path: 'claims/:id', component: ClaimDetail, title: 'Claim · ClaimTrack' },
      { path: 'notifications', component: Notifications, title: 'Notifications · ClaimTrack' },
    ],
  },
  {
    path: 'staff',
    canActivate: [roleGuard('Officer', 'Manager')],
    children: [
      { path: 'queue', component: Queue, title: 'Work queue · ClaimTrack' },
      { path: 'dashboard', component: Dashboard, title: 'Dashboard · ClaimTrack' },
      { path: 'claims/:id', component: Assessment, title: 'Claim assessment · ClaimTrack' },
    ],
  },
  { path: '', pathMatch: 'full', redirectTo: home },
  { path: '**', redirectTo: home },
];
