import { Routes } from '@angular/router';

export const CLAIMS_LIST_ROUTES: Routes = [
  {
    path: '',
    title: 'Claims',
    loadComponent: () => import('./claims-list.page').then((m) => m.ClaimsListPage),
  },
];
