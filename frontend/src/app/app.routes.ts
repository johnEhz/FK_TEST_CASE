import { Routes } from '@angular/router';

import { authGuard, guestGuard } from './core/auth/auth.guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'login' },
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Ingresar | Pronto pago',
    loadComponent: () => import('./features/login/login').then((m) => m.Login),
  },
  {
    path: 'invoices',
    canActivate: [authGuard],
    data: { roles: ['SUPPLIER'] },
    title: 'Facturas | Pronto pago',
    loadComponent: () => import('./features/invoices/invoices-page').then((m) => m.InvoicesPage),
  },
  {
    path: 'credit',
    canActivate: [authGuard],
    data: { roles: ['OPERATOR'] },
    title: 'Cupo | Pronto pago',
    loadComponent: () => import('./features/credit/credit-page').then((m) => m.CreditPage),
  },
  { path: '**', redirectTo: 'login' },
];
