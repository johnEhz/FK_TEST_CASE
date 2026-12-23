import { Route, Routes } from '@angular/router';

import { authGuard } from './core/guards/auth-guard';
import { guestGuard } from './core/guards/guest-guard';
import { rolePrefixGuard } from './core/guards/role-prefix-guard';

/** Lista y detalle de negociaciones: las dos áreas las usan. Los enlaces entre ambas son relativos. */
const negotiationRoutes = (): Route => ({
  path: 'negotiations',
  children: [
    {
      path: '',
      title: 'Negociaciones | Pronto pago',
      loadComponent: () =>
        import('./features/negotiations/pages/negotiations-page/negotiations-page').then((m) => m.NegotiationsPage),
    },
    {
      path: ':id',
      title: 'Detalle de negociación | Pronto pago',
      loadComponent: () =>
        import('./features/negotiations/pages/negotiation-detail-page/negotiation-detail-page').then(
          (m) => m.NegotiationDetailPage,
        ),
    },
  ],
});

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'login' },
  {
    path: 'login',
    canActivate: [guestGuard],
    title: 'Ingresar | Pronto pago',
    loadComponent: () => import('./features/login/pages/login/login').then((m) => m.Login),
  },
  {
    path: 'provider',
    canActivate: [authGuard, rolePrefixGuard],
    data: { role: 'SUPPLIER' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'invoices' },
      {
        path: 'invoices',
        title: 'Facturas | Pronto pago',
        loadComponent: () =>
          import('./features/invoices/pages/invoices-page/invoices-page').then((m) => m.InvoicesPage),
      },
      {
        path: 'quote',
        title: 'Cotización | Pronto pago',
        loadComponent: () => import('./features/negotiations/pages/quote-page/quote-page').then((m) => m.QuotePage),
      },
      negotiationRoutes(),
    ],
  },
  {
    path: 'operation',
    canActivate: [authGuard, rolePrefixGuard],
    data: { role: 'OPERATOR' },
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'negotiations' },
      negotiationRoutes(),
      {
        path: 'credit',
        title: 'Cupo | Pronto pago',
        loadComponent: () => import('./features/credit/pages/credit-page/credit-page').then((m) => m.CreditPage),
      },
    ],
  },
  {
    path: '**',
    title: 'Página no encontrada | Pronto pago',
    loadComponent: () => import('./features/not-found/pages/not-found/not-found').then((m) => m.NotFound),
  },
];
