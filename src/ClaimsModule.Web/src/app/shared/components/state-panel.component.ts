import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';

export type PanelState = 'loading' | 'empty' | 'error';

/** Loading, empty and error states shared by every data view ([S] §11.4, §11.1 empty state). */
@Component({
  selector: 'app-state-panel',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatIconModule, MatProgressSpinnerModule],
  template: `
    <div class="panel" [attr.role]="state() === 'error' ? 'alert' : 'status'" [attr.aria-busy]="state() === 'loading'">
      @switch (state()) {
        @case ('loading') {
          <mat-spinner diameter="36" aria-label="Loading" />
          <p class="muted">{{ message() || 'Loading…' }}</p>
        }
        @case ('empty') {
          <mat-icon aria-hidden="true">inbox</mat-icon>
          <p>{{ message() || 'Nothing here yet.' }}</p>
          <ng-content />
        }
        @case ('error') {
          <mat-icon aria-hidden="true" class="error-icon">error_outline</mat-icon>
          <p>{{ message() || 'Something went wrong while loading this data.' }}</p>
          <button mat-stroked-button type="button" (click)="retry.emit()">Try again</button>
        }
      }
    </div>
  `,
  styles: `
    .panel {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 8px;
      padding: 32px 16px;
      text-align: center;
    }
    mat-icon {
      font-size: 40px;
      width: 40px;
      height: 40px;
      color: var(--mat-sys-on-surface-variant);
    }
    .error-icon {
      color: var(--mat-sys-error);
    }
    p {
      margin: 0;
    }
  `,
})
export class StatePanelComponent {
  readonly state = input.required<PanelState>();
  readonly message = input<string>('');
  readonly retry = output();
}
