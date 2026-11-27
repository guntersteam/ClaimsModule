import { Clipboard } from '@angular/cdk/clipboard';
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatTooltipModule } from '@angular/material/tooltip';
import { NotificationService } from '../../core/http/notification.service';

@Component({
  selector: 'app-copy-button',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatIconModule, MatTooltipModule],
  template: `
    <button mat-icon-button type="button" [matTooltip]="'Copy ' + label()" [attr.aria-label]="'Copy ' + label()" (click)="copy()">
      <mat-icon>content_copy</mat-icon>
    </button>
  `,
})
export class CopyButtonComponent {
  readonly value = input.required<string>();
  readonly label = input('value');

  private readonly clipboard = inject(Clipboard);
  private readonly notifications = inject(NotificationService);

  protected copy(): void {
    if (this.clipboard.copy(this.value())) {
      this.notifications.info(`${this.value()} copied to the clipboard.`);
    }
  }
}
