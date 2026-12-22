import { Routes } from '@angular/router';

import { authGuard } from './core/guards/auth-guard';
import { guestGuard } from './core/guards/guest-guard';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'login' },
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Ingresar | Pronto pago',
    loadComponent: () => import('./features/login/pages/login/login').then((m) => m.Login),
  },
  {
    path: 'invoices',
    canActivate: [authGuard],
    data: { roles: ['SUPPLIER'] },
    title: 'Facturas | Pronto pago',
    loadComponent: () => import('./features/invoices/pages/invoices-page/invoices-page').then((m) => m.InvoicesPage),
  },
  {
    path: 'quote',
    canActivate: [authGuard],
    data: { roles: ['SUPPLIER'] },
    title: 'Cotización | Pronto pago',
    loadComponent: () => import('./features/negotiations/pages/quote-page/quote-page').then((m) => m.QuotePage),
  },
  {
    path: 'credit',
    canActivate: [authGuard],
    data: { roles: ['OPERATOR'] },
    title: 'Cupo | Pronto pago',
    loadComponent: () => import('./features/credit/pages/credit-page/credit-page').then((m) => m.CreditPage),
  },
  {
    path: 'negotiations',
    canActivate: [authGuard],
    title: 'Negociaciones | Pronto pago',
    loadComponent: () =>
      import('./features/negotiations/pages/negotiations-page/negotiations-page').then((m) => m.NegotiationsPage),
  },
  {
    path: 'negotiations/:id',
    canActivate: [authGuard],
    title: 'Detalle de negociación | Pronto pago',
    loadComponent: () =>
      import('./features/negotiations/pages/negotiation-detail-page/negotiation-detail-page').then(
        (m) => m.NegotiationDetailPage,
      ),
  },
  { path: '**', redirectTo: 'login' },
];
