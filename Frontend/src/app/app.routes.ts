import { Routes } from '@angular/router';
import {
  accountSelectionGuard,
  authGuard,
  guestGuard,
  pendingOtpGuard,
} from './core/guards/auth.guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Sign in · Dentilligent',
    loadComponent: () => import('./features/auth/login/login.component').then((m) => m.LoginComponent),
  },
  {
    path: 'login/verify',
    canActivate: [pendingOtpGuard],
    title: 'Enter code · Dentilligent',
    loadComponent: () =>
      import('./features/auth/otp-verification/otp-verification.component').then((m) => m.OtpVerificationComponent),
  },
  {
    path: 'login/select-account',
    canActivate: [accountSelectionGuard],
    title: 'Choose account · Dentilligent',
    loadComponent: () =>
      import('./features/auth/account-select/account-select.component').then((m) => m.AccountSelectComponent),
  },
  {
    // Signed-in area: shared top bar and navigation.
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./shared/shell/shell.component').then((m) => m.ShellComponent),
    children: [
      {
        path: 'dashboard',
        title: 'Dashboard · Dentilligent',
        loadComponent: () => import('./features/dashboard/dashboard.component').then((m) => m.DashboardComponent),
      },
      {
        path: 'profile',
        title: 'My profile · Dentilligent',
        loadComponent: () => import('./features/profile/profile.component').then((m) => m.ProfileComponent),
      },
    ],
  },
  {
    path: '**',
    title: 'Not found · Dentilligent',
    loadComponent: () => import('./features/not-found/not-found.component').then((m) => m.NotFoundComponent),
  },
];
