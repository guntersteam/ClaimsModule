import { CurrencyPipe, DatePipe } from "@angular/common";
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  inject,
  signal,
} from "@angular/core";
import { FormControl, ReactiveFormsModule } from "@angular/forms";
import { MatButtonModule } from "@angular/material/button";
import { MatFormFieldModule } from "@angular/material/form-field";
import { MatIconModule } from "@angular/material/icon";
import { MatInputModule } from "@angular/material/input";
import { PermissionsService } from "../../../core/auth/permissions.service";
import { BadgeComponent } from "../../../shared/components/badge.component";
import { HumanizePipe } from "../../../shared/pipes/humanize.pipe";
import { ClaimDetailStore } from "../claim-detail.store";

const noop = (): void => undefined;

@Component({
  selector: "app-overview-tab",
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    CurrencyPipe,
    DatePipe,
    ReactiveFormsModule,
    MatButtonModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    BadgeComponent,
    HumanizePipe,
  ],
  template: `
    @if (store.claim(); as claim) {
      <div class="grid">
        <section class="card" aria-labelledby="loss-title">
          <h2 id="loss-title">Loss event</h2>
          <dl>
            <dt>Loss date</dt>
            <dd>{{ claim.lossEvent.lossDate | date: "medium" }}</dd>
            <dt>Cause of loss</dt>
            <dd>
              {{
                claim.lossEvent.causeOfLossName ??
                  claim.lossEvent.causeOfLossCode
              }}
              ({{ claim.lossEvent.causeOfLossCode }})
            </dd>
            <dt>Location</dt>
            <dd>{{ claim.lossEvent.lossLocation || "—" }}</dd>
            <dt>Description</dt>
            <dd class="description">{{ claim.lossEvent.lossDescription }}</dd>
            <dt>Severity</dt>
            <dd>
              @if (claim.severity) {
                <app-badge
                  [tone]="
                    claim.severity === 'Catastrophic' ||
                    claim.severity === 'Critical'
                      ? 'danger'
                      : 'neutral'
                  "
                  >{{ claim.severity }}</app-badge
                >
              } @else {
                <app-badge tone="neutral">Not assessed</app-badge>
              }
            </dd>
            <dt>Estimated loss amount</dt>
            <dd>
              {{
                claim.lossEvent.estimatedLossAmount !== null
                  ? (claim.lossEvent.estimatedLossAmount | currency: "USD")
                  : "—"
              }}
            </dd>
            <dt>Reported</dt>
            <dd>{{ claim.reportedDate | date: "medium" }}</dd>
            @if (claim.closedAt) {
              <dt>Closed</dt>
              <dd>
                {{ claim.closedAt | date: "medium" }} —
                {{ claim.closureReason }}
              </dd>
            }
          </dl>
        </section>

        <section class="card" aria-labelledby="notes-title">
          <div class="heading">
            <h2 id="notes-title">Claim notes</h2>
            @if (!editing() && !locked()) {
              <button
                mat-button
                type="button"
                (click)="edit(claim.notes)"
                data-testid="edit-notes"
              >
                <mat-icon>edit</mat-icon>
                Edit
              </button>
            }
          </div>
          @if (editing()) {
            <mat-form-field class="full-width">
              <mat-label>Notes</mat-label>
              <textarea
                matInput
                [formControl]="notes"
                rows="6"
                data-testid="notes-input"
              ></textarea>
            </mat-form-field>
            <div class="actions">
              <button mat-button type="button" (click)="editing.set(false)">
                Cancel
              </button>
              <button
                mat-flat-button
                type="button"
                [disabled]="store.busy() !== null"
                (click)="save()"
                data-testid="save-notes"
              >
                Save notes
              </button>
            </div>
          } @else {
            <p class="notes" data-testid="notes-text">
              {{ claim.notes || "No notes yet." }}
            </p>
          }
        </section>

        <section class="card wide" aria-labelledby="risk-title">
          <h2 id="risk-title">Risk objects</h2>
          @if (claim.riskObjects.length) {
            <ul class="risks">
              @for (risk of claim.riskObjects; track risk.riskObjectId) {
                <li>
                  <app-badge tone="neutral">{{
                    risk.assetType | humanize
                  }}</app-badge>
                  <strong>{{ risk.assetDescription }}</strong>
                  @if (risk.isPrimary) {
                    <app-badge tone="info">Primary</app-badge>
                  }
                  <span class="muted"
                    >{{ risk.damageDescription ?? "" }}
                    {{
                      risk.assetReference ? "· Ref " + risk.assetReference : ""
                    }}</span
                  >
                </li>
              }
            </ul>
          } @else {
            <p class="muted">No risk objects were recorded at intake.</p>
          }
        </section>
      </div>
    }
  `,
  styles: `
    .grid {
      display: grid;
      gap: 16px;
    }
    .wide {
      grid-column: 1 / -1;
    }
    h2 {
      font: var(--mat-sys-title-medium);
      margin-bottom: 8px;
    }
    .heading {
      display: flex;
      align-items: center;
      justify-content: space-between;
    }
    dl {
      display: grid;
      grid-template-columns: 170px 1fr;
      gap: 6px 12px;
      margin: 0;
    }
    dt {
      color: var(--mat-sys-on-surface-variant);
    }
    dd {
      margin: 0;
    }
    .description,
    .notes {
      white-space: pre-wrap;
    }
    .actions {
      display: flex;
      justify-content: flex-end;
      gap: 8px;
    }
    .risks {
      list-style: none;
      padding: 0;
      margin: 0;
      display: grid;
      gap: 8px;
    }
    .risks li {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 8px;
    }
  `,
})
export class OverviewTabComponent {
  protected readonly store = inject(ClaimDetailStore);
  private readonly permissions = inject(PermissionsService);
  protected readonly editing = signal(false);
  protected readonly notes = new FormControl("", { nonNullable: true });
  protected readonly locked = computed(() => {
    const claim = this.store.claim();
    return !claim || this.permissions.isLocked(claim);
  });

  protected edit(current: string | null): void {
    this.notes.setValue(current ?? "");
    this.editing.set(true);
  }

  protected save(): void {
    const value = this.notes.value.trim();
    this.store
      .updateNotes(value.length ? value : null)
      .subscribe({ next: () => this.editing.set(false), error: noop });
  }
}
