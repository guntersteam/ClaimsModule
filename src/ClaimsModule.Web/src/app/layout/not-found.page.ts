import { ChangeDetectionStrategy, Component } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found-page',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatIconModule, RouterLink],
  template: `
    <section class="page not-found">
      <mat-icon aria-hidden="true">search_off</mat-icon>
      <h1>Page not found</h1>
      <p class="muted">The page you were looking for doesn't exist, or you don't have access to it.</p>
      <a mat-flat-button routerLink="/claims">Back to claims</a>
    </section>
  `,
  styles: `
    .not-found {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 12px;
      padding-top: 64px;
      text-align: center;
    }
    mat-icon {
      font-size: 48px;
      width: 48px;
      height: 48px;
    }
  `,
})
export class NotFoundPage {}
