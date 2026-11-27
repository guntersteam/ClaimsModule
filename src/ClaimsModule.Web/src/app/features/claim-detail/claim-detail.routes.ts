import { Routes } from '@angular/router';

export const CLAIM_DETAIL_ROUTES: Routes = [
  {
    path: '',
    title: 'Claim',
    loadComponent: () => import('./claim-detail.page').then((m) => m.ClaimDetailPage),
  },
];
