import { inject } from '@angular/core';
import { MatDialog } from '@angular/material/dialog';
import { CanDeactivateFn, Routes } from '@angular/router';
import { map, of } from 'rxjs';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../shared/components/confirm-dialog.component';
import { FnolIntakePage } from './fnol-intake.page';

/** Leaving a half-filled FNOL asks first, so entered data isn't lost by accident. */
const confirmLeave: CanDeactivateFn<FnolIntakePage> = (page) => {
  if (!page.hasUnsavedChanges()) {
    return of(true);
  }
  return inject(MatDialog)
    .open<ConfirmDialogComponent, ConfirmDialogData>(ConfirmDialogComponent, {
      data: { title: 'Discard this claim?', message: 'The details you entered will be lost.', confirmText: 'Discard', destructive: true },
    })
    .afterClosed()
    .pipe(map((result) => !!result));
};

export const FNOL_INTAKE_ROUTES: Routes = [
  {
    path: '',
    title: 'Log new claim',
    component: FnolIntakePage,
    canDeactivate: [confirmLeave],
  },
];
