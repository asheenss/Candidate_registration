import { Routes } from '@angular/router';
import { adminGuard } from './core/auth.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'register' },
  {
    path: 'register',
    title: 'Candidate Registration',
    loadComponent: () => import('./registration/registration').then((m) => m.Registration),
  },
  {
    path: 'candidates',
    title: 'Candidate Directory',
    canActivate: [adminGuard],
    loadComponent: () => import('./directory/directory').then((m) => m.Directory),
  },
  {
    path: 'candidates/:id',
    title: 'Candidate Details',
    canActivate: [adminGuard],
    loadComponent: () => import('./details/details').then((m) => m.Details),
  },
  {
    path: 'dashboard',
    title: 'Dashboard',
    canActivate: [adminGuard],
    loadComponent: () => import('./dashboard/dashboard').then((m) => m.Dashboard),
  },
  {
    path: 'activity',
    title: 'Activity Log',
    canActivate: [adminGuard],
    loadComponent: () => import('./activity/activity').then((m) => m.Activity),
  },
  {
    path: 'login',
    title: 'Sign In',
    loadComponent: () => import('./login/login').then((m) => m.Login),
  },
  { path: '**', redirectTo: 'register' },
];
