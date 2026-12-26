import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/guards/auth.guard';

// `title` names each page: it feeds the browser tab and the title in the top bar.
export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign in',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/login/login').then((m) => m.Login),
  },
  {
    path: 'register',
    title: 'Create account',
    canActivate: [guestGuard],
    loadComponent: () => import('./features/auth/register/register').then((m) => m.Register),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell/shell').then((m) => m.Shell),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
      {
        path: 'dashboard',
        title: 'Dashboard',
        data: { defaultView: 'monthly' },
        loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
      },
      {
        // Same component as the dashboard, opened on the yearly view.
        path: 'summary',
        title: 'Summary',
        data: { defaultView: 'yearly' },
        loadComponent: () => import('./features/dashboard/dashboard').then((m) => m.Dashboard),
      },
      {
        path: 'monthly',
        title: 'Monthly Expenses',
        loadComponent: () => import('./features/monthly/monthly-expenses/monthly-expenses').then((m) => m.MonthlyExpenses),
      },
      {
        path: 'expenses',
        children: [
          {
            path: '',
            title: 'Expenses',
            loadComponent: () => import('./features/expenses/expense-list/expense-list').then((m) => m.ExpenseList),
          },
          {
            path: 'new',
            title: 'Add expense',
            loadComponent: () => import('./features/expenses/expense-form/expense-form').then((m) => m.ExpenseForm),
          },
          {
            path: ':id/edit',
            title: 'Edit expense',
            loadComponent: () => import('./features/expenses/expense-form/expense-form').then((m) => m.ExpenseForm),
          },
        ],
      },
      {
        path: 'categories',
        title: 'Categories',
        loadComponent: () => import('./features/categories/categories').then((m) => m.Categories),
      },
      {
        path: 'settings',
        title: 'Settings',
        loadComponent: () => import('./features/settings/settings').then((m) => m.Settings),
      },
      // Inside the shell, so a signed-in user keeps the navigation; a signed-out user is sent to login by authGuard.
      {
        path: '**',
        title: 'Page not found',
        loadComponent: () => import('./features/not-found/not-found').then((m) => m.NotFound),
      },
    ],
  },
];
