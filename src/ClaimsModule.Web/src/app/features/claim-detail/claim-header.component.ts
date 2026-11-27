import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, Injector } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatMenuModule } from '@angular/material/menu';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ClaimStatus, Policy } from '../../core/api/api.models';
import { PermissionsService } from '../../core/auth/permissions.service';
import { StatusBadgeComponent } from '../../shared/components/badge.component';
import { CopyButtonComponent } from '../../shared/components/copy-button.component';
import { claimStatusLabel } from '../../shared/labels';
import { AssignHandlerDialogComponent, AssignHandlerDialogData, LinkPolicyDialogComponent, LinkPolicyDialogData } from './claim-dialogs.component';
import { ClaimDetailStore } from './claim-detail.store';
import { TransitionDialogComponent, TransitionDialogData, TransitionDialogResult } from './transition-dialog.component';

const noop = (): void => undefined;

/**
 * [S] §11.3 header (always visible): claim number (copyable), status, policy and client, loss date and cause,
 * assigned handler, and the transition menu built from the valid next statuses. Also hosts the P3-4 actions
 * (assign handler, link policy).
 */
@Component({
  selector: 'app-claim-header',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatButtonModule, MatIconModule, MatMenuModule, MatTooltipModule, StatusBadgeComponent, CopyButtonComponent],
  template: `
    @if (store.claim(); as claim) {
      <header class="header card">
        <div class="title-row">
          <div class="title">
            <h1 data-testid="claim-number">{{ claim.claimNumber }}</h1>
            <app-copy-button [value]="claim.claimNumber" label="claim number" />
            <app-status-badge [status]="claim.status" data-testid="claim-status" />
            @if (claim.isSlaBreached) {
              <span class="sla" matTooltip="Not updated for more than 48 hours"><mat-icon aria-hidden="true">schedule</mat-icon>SLA breached</span>
            }
          </div>
          <div class="actions">
            @if (transitions().length) {
              <button mat-flat-button type="button" [matMenuTriggerFor]="statusMenu" [disabled]="store.busy() !== null" data-testid="change-status">
                Change status
                <mat-icon iconPositionEnd>arrow_drop_down</mat-icon>
              </button>
              <mat-menu #statusMenu="matMenu">
                @for (target of transitions(); track target) {
                  <button mat-menu-item type="button" (click)="transition(target)" [attr.data-testid]="'transition-' + target">
                    {{ label(target) }}
                  </button>
                }
              </mat-menu>
            }
          </div>
        </div>

        <dl class="facts">
          <div>
            <dt>Policy</dt>
            <dd>
              @if (claim.policyNumber) {
                <span data-testid="header-policy">{{ claim.policyNumber }} · {{ claim.clientName }}</span>
              } @else {
                <span class="muted" data-testid="header-policy">No policy linked</span>
              }
              @if (canLinkPolicy()) {
                <button mat-button type="button" (click)="linkPolicy(!!claim.policyId)" data-testid="link-policy">
                  {{ claim.policyId ? 'Change' : 'Link policy' }}
                </button>
              }
            </dd>
          </div>
          <div>
            <dt>Loss date</dt>
            <dd>{{ claim.lossEvent.lossDate | date: 'medium' }}</dd>
          </div>
          <div>
            <dt>Cause of loss</dt>
            <dd>{{ claim.lossEvent.causeOfLossName ?? claim.lossEvent.causeOfLossCode }}</dd>
          </div>
          <div>
            <dt>Assigned handler</dt>
            <dd>
              <span data-testid="assigned-handler">{{ claim.assignedHandlerName ?? 'Unassigned' }}</span>
              @if (permissions.canAssignHandler() && !permissions.isLocked(claim)) {
                <button mat-button type="button" (click)="assignHandler(claim.assignedHandlerId)" data-testid="assign-handler">
                  {{ claim.assignedHandlerId ? 'Reassign' : 'Assign' }}
                </button>
              }
            </dd>
          </div>
        </dl>
      </header>
    }
  `,
  styles: `
    .header {
      display: grid;
      gap: 8px;
    }
    .title-row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      justify-content: space-between;
      gap: 12px;
    }
    .title {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }
    h1 {
      font: var(--mat-sys-headline-small);
      letter-spacing: 0.5px;
    }
    .sla {
      display: inline-flex;
      align-items: center;
      gap: 4px;
      color: var(--mat-sys-error);
      font: var(--mat-sys-label-large);
    }
    .facts {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
      gap: 8px 24px;
      margin: 0;
    }
    dt {
      font: var(--mat-sys-label-medium);
      color: var(--mat-sys-on-surface-variant);
    }
    dd {
      margin: 0;
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 4px;
      min-height: 36px;
    }
  `,
})
export class ClaimHeaderComponent {
  protected readonly store = inject(ClaimDetailStore);
  protected readonly permissions = inject(PermissionsService);
  private readonly dialog = inject(MatDialog);
  private readonly injector = inject(Injector);

  /** Valid next statuses from the API, minus those the user's role can't perform (Reopen: Supervisor+). */
  protected readonly transitions = computed<ClaimStatus[]>(() =>
    (this.store.claim()?.validNextStatuses ?? []).filter((s) => this.permissions.canTransitionTo(s)),
  );

  protected readonly canLinkPolicy = computed(() => {
    const claim = this.store.claim();
    return !!claim && this.permissions.canLinkPolicy(claim, this.store.hasReserveTransactions());
  });

  protected label(status: ClaimStatus): string {
    return status === 'Reopened' ? 'Reopen' : claimStatusLabel(status);
  }

  protected transition(target: ClaimStatus): void {
    this.dialog
      .open<TransitionDialogComponent, TransitionDialogData, TransitionDialogResult>(TransitionDialogComponent, {
        data: { target },
        injector: this.injector,
        autoFocus: 'first-tabbable',
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.store
            .changeStatus({ targetStatus: target, reason: result.reason, acknowledgeOpenReserves: result.acknowledgeOpenReserves })
            .subscribe({ error: noop });
        }
      });
  }

  protected assignHandler(currentHandlerId: string | null): void {
    this.dialog
      .open<AssignHandlerDialogComponent, AssignHandlerDialogData, string>(AssignHandlerDialogComponent, { data: { currentHandlerId } })
      .afterClosed()
      .subscribe((handlerId) => {
        if (handlerId && handlerId !== currentHandlerId) {
          this.store.assignHandler(handlerId).subscribe({ error: noop });
        }
      });
  }

  protected linkPolicy(relink: boolean): void {
    this.dialog
      .open<LinkPolicyDialogComponent, LinkPolicyDialogData, Policy>(LinkPolicyDialogComponent, { data: { relink } })
      .afterClosed()
      .subscribe((policy) => {
        if (policy) {
          this.store.linkPolicy(policy.policyId).subscribe({ error: noop });
        }
      });
  }
}
