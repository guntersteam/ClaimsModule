import { Routes } from '@angular/router';
import { authGuard } from './core/auth/auth.guard';

// [S] §11.4: one lazily loaded chunk per feature (ClaimsList, ClaimDetail, FnolIntake). With standalone Angular the
// feature "module" is a lazily loaded routes file; there are no NgModules.
export const routes: Routes = [
  {
    path: 'login',
    title: 'Sign in',
    loadComponent: () => import('./features/login/login.page').then((m) => m.LoginPage),
  },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell.component').then((m) => m.ShellComponent),
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'claims' },
      {
        path: 'claims/new',
        loadChildren: () => import('./features/fnol-intake/fnol-intake.routes').then((m) => m.FNOL_INTAKE_ROUTES),
      },
      {
        path: 'claims/:claimId',
        loadChildren: () => import('./features/claim-detail/claim-detail.routes').then((m) => m.CLAIM_DETAIL_ROUTES),
      },
      {
        path: 'claims',
        loadChildren: () => import('./features/claims-list/claims-list.routes').then((m) => m.CLAIMS_LIST_ROUTES),
      },
      {
        path: '**',
        title: 'Not found',
        loadComponent: () => import('./layout/not-found.page').then((m) => m.NotFoundPage),
      },
    ],
  },
];
