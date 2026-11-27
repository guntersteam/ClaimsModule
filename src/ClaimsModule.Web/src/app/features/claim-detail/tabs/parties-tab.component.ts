import { ChangeDetectionStrategy, Component, computed, inject, input, signal, viewChild } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTableModule } from '@angular/material/table';
import { MatTooltipModule } from '@angular/material/tooltip';
import { ApiError } from '../../../core/api/api-error';
import { Party, PartyInput } from '../../../core/api/api.models';
import { PermissionsService } from '../../../core/auth/permissions.service';
import { BadgeComponent } from '../../../shared/components/badge.component';
import { ConfirmDialogComponent, ConfirmDialogData } from '../../../shared/components/confirm-dialog.component';
import { PartyFormComponent } from '../../../shared/components/party-form.component';
import { HumanizePipe } from '../../../shared/pipes';
import { ClaimDetailStore } from '../claim-detail.store';

const noop = (): void => undefined;

/** [S] §11.3 tab 2: parties with role, name, contact and active status; inline add; remove (not the last Claimant, BR-P-01). */
@Component({
  selector: 'app-parties-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [MatButtonModule, MatIconModule, MatTableModule, MatTooltipModule, BadgeComponent, PartyFormComponent, HumanizePipe],
  template: `
    @if (store.claim(); as claim) {
      <section class="card">
        <div class="heading">
          <h2>Parties</h2>
          @if (!adding() && !locked()) {
            <button mat-flat-button type="button" (click)="adding.set(true)" data-testid="add-party">
              <mat-icon>person_add</mat-icon>
              Add party
            </button>
          }
        </div>

        @if (adding()) {
          <div class="add-form">
            <app-party-form
              submitLabel="Save party"
              [busy]="store.busy() === 'add-party'"
              [cancellable]="true"
              defaultRole="Witness"
              (submitted)="add($event)"
              (cancelled)="adding.set(false)"
            />
          </div>
        }

        <div class="table-scroll">
          <table mat-table [dataSource]="claim.parties" aria-label="Parties">
            <ng-container matColumnDef="role">
              <th mat-header-cell *matHeaderCellDef scope="col">Role</th>
              <td mat-cell *matCellDef="let party">
                <app-badge [tone]="party.role === 'Claimant' ? 'info' : 'neutral'">{{ party.role | humanize }}</app-badge>
              </td>
            </ng-container>
            <ng-container matColumnDef="name">
              <th mat-header-cell *matHeaderCellDef scope="col">Name</th>
              <td mat-cell *matCellDef="let party">
                {{ party.displayName }} <span class="muted">({{ party.partyType | humanize }})</span>
              </td>
            </ng-container>
            <ng-container matColumnDef="contact">
              <th mat-header-cell *matHeaderCellDef scope="col">Contact</th>
              <td mat-cell *matCellDef="let party">
                <div>{{ party.email ?? '' }}</div>
                <div>{{ party.phone ?? '' }}</div>
                @if (!party.email && !party.phone) {
                  <span class="muted">—</span>
                }
              </td>
            </ng-container>
            <ng-container matColumnDef="status">
              <th mat-header-cell *matHeaderCellDef scope="col">Status</th>
              <td mat-cell *matCellDef="let party">
                <app-badge [tone]="party.isActive ? 'success' : 'neutral'">{{ party.isActive ? 'Active' : 'Inactive' }}</app-badge>
              </td>
            </ng-container>
            <ng-container matColumnDef="actions">
              <th mat-header-cell *matHeaderCellDef scope="col"><span class="visually-hidden">Actions</span></th>
              <td mat-cell *matCellDef="let party" class="actions">
                @if (party.isActive) {
                  <span [matTooltip]="removeBlockedReason(party) ?? ''">
                    <button
                      mat-button
                      type="button"
                      [disabled]="!!removeBlockedReason(party) || store.busy() !== null"
                      (click)="remove(party)"
                      [attr.data-testid]="'remove-party-' + party.partyId"
                    >
                      Remove
                    </button>
                  </span>
                }
              </td>
            </ng-container>
            <tr mat-header-row *matHeaderRowDef="columns"></tr>
            <tr mat-row *matRowDef="let party; columns: columns" [class.highlight]="party.partyId === highlight()"></tr>
          </table>
        </div>
      </section>
    }
  `,
  styles: `
    .heading {
      display: flex;
      align-items: center;
      justify-content: space-between;
      margin-bottom: 8px;
    }
    h2 {
      font: var(--mat-sys-title-medium);
    }
    .add-form {
      padding: 12px;
      margin-bottom: 12px;
      border: 1px dashed var(--mat-sys-outline-variant);
      border-radius: 8px;
    }
    table {
      width: 100%;
      min-width: 640px;
    }
    .actions {
      text-align: right;
    }
    .highlight {
      background: var(--tone-info-bg);
    }
  `,
})
export class PartiesTabComponent {
  readonly highlight = input<string | null>(null);

  protected readonly store = inject(ClaimDetailStore);
  private readonly permissions = inject(PermissionsService);
  private readonly dialog = inject(MatDialog);
  private readonly partyForm = viewChild(PartyFormComponent);

  protected readonly columns = ['role', 'name', 'contact', 'status', 'actions'];
  protected readonly adding = signal(false);
  protected readonly locked = computed(() => {
    const claim = this.store.claim();
    return !claim || this.permissions.isLocked(claim);
  });
  private readonly activeClaimants = computed(() => (this.store.claim()?.parties ?? []).filter((p) => p.isActive && p.role === 'Claimant').length);

  protected removeBlockedReason(party: Party): string | null {
    if (this.locked()) {
      return 'Parties cannot be changed on a closed or withdrawn claim.';
    }
    if (party.role === 'Claimant' && this.activeClaimants() <= 1) {
      return 'The last active Claimant cannot be removed (BR-P-01).';
    }
    return null;
  }

  protected add(party: PartyInput): void {
    this.store.addParty(party).subscribe({
      next: () => {
        this.partyForm()?.reset();
        this.adding.set(false);
      },
      error: (error: ApiError) => {
        if (error.status === 422) {
          this.partyForm()?.showServerErrors(error);
        }
      },
    });
  }

  protected remove(party: Party): void {
    this.dialog
      .open<ConfirmDialogComponent, ConfirmDialogData>(ConfirmDialogComponent, {
        data: {
          title: 'Remove party?',
          message: `${party.displayName} (${party.role}) will be marked inactive. The change is recorded in the audit log.`,
          confirmText: 'Remove party',
          destructive: true,
        },
      })
      .afterClosed()
      .subscribe((result) => {
        if (result) {
          this.store.removeParty(party.partyId).subscribe({ error: noop });
        }
      });
  }
}
