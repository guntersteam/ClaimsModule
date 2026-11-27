import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, output, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { MatTableModule } from '@angular/material/table';
import { Subscription } from 'rxjs';
import { AuditEntry, PagedResult } from '../../../core/api/api.models';
import { ClaimsApi } from '../../../core/api/claims-api.service';
import { BadgeComponent } from '../../../shared/components/badge.component';
import { StatePanelComponent } from '../../../shared/components/state-panel.component';
import { auditTone } from '../../../shared/labels';
import { UserNamePipe } from '../../../shared/pipes';
import { ClaimDetailStore } from '../claim-detail.store';

export type DetailTab = 'overview' | 'parties' | 'reserves' | 'documents' | 'audit';

/** Where an audit entry's related entity is shown (null = no link). */
export function relatedTab(entry: AuditEntry): DetailTab | null {
  switch (entry.relatedEntityType) {
    case 'ReserveTransaction':
      return 'reserves';
    case 'ClaimDocument':
      return 'documents';
    case 'ClaimParty':
      return 'parties';
    default:
      return null;
  }
}

const PAGE_SIZE = 20;

/** [S] §11.3 tab 5: reverse-chronological, paginated, read-only audit events with a link to the related entity. */
@Component({
  selector: 'app-audit-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatButtonModule, MatPaginatorModule, MatTableModule, BadgeComponent, StatePanelComponent, UserNamePipe],
  template: `
    <section class="card">
      <h2>Audit log</h2>
      @if (state() === 'error') {
        <app-state-panel state="error" message="The audit log could not be loaded." (retry)="load(page())" />
      } @else if (state() === 'loading' && !result()) {
        <app-state-panel state="loading" message="Loading audit log…" />
      } @else if (result(); as result) {
        @if (result.items.length) {
          <div class="table-scroll">
            <table mat-table [dataSource]="result.items" aria-label="Audit log">
              <ng-container matColumnDef="time">
                <th mat-header-cell *matHeaderCellDef scope="col">Timestamp</th>
                <td mat-cell *matCellDef="let entry">{{ entry.createdAt | date: 'medium' }}</td>
              </ng-container>
              <ng-container matColumnDef="event">
                <th mat-header-cell *matHeaderCellDef scope="col">Event</th>
                <td mat-cell *matCellDef="let entry">
                  <app-badge [tone]="tone(entry.eventType)" [attr.data-testid]="'audit-' + entry.eventType">{{ entry.eventType }}</app-badge>
                </td>
              </ng-container>
              <ng-container matColumnDef="description">
                <th mat-header-cell *matHeaderCellDef scope="col">Description</th>
                <td mat-cell *matCellDef="let entry">{{ entry.description }}</td>
              </ng-container>
              <ng-container matColumnDef="user">
                <th mat-header-cell *matHeaderCellDef scope="col">User</th>
                <td mat-cell *matCellDef="let entry">{{ entry.createdByUserId | userName }}</td>
              </ng-container>
              <ng-container matColumnDef="related">
                <th mat-header-cell *matHeaderCellDef scope="col">Related</th>
                <td mat-cell *matCellDef="let entry">
                  @if (linkOf(entry); as tab) {
                    <button mat-button type="button" (click)="openRelated.emit({ tab, id: entry.relatedEntityId })">View</button>
                  }
                </td>
              </ng-container>
              <tr mat-header-row *matHeaderRowDef="columns"></tr>
              <tr mat-row *matRowDef="let entry; columns: columns"></tr>
            </table>
          </div>
          <mat-paginator
            [length]="result.totalCount"
            [pageIndex]="page() - 1"
            [pageSize]="pageSize"
            [hidePageSize]="true"
            showFirstLastButtons
            (page)="changePage($event)"
            aria-label="Audit log pages"
          />
        } @else {
          <app-state-panel state="empty" message="No audit entries yet." />
        }
      }
    </section>
  `,
  styles: `
    h2 {
      font: var(--mat-sys-title-medium);
      margin-bottom: 8px;
    }
    table {
      width: 100%;
      min-width: 820px;
    }
    .mat-column-event,
    .mat-column-time {
      white-space: nowrap;
    }
  `,
})
export class AuditTabComponent {
  readonly openRelated = output<{ tab: DetailTab; id: string }>();

  private readonly store = inject(ClaimDetailStore);
  private readonly claimsApi = inject(ClaimsApi);

  protected readonly columns = ['time', 'event', 'description', 'user', 'related'];
  protected readonly pageSize = PAGE_SIZE;
  protected readonly page = signal(1);
  protected readonly result = signal<PagedResult<AuditEntry> | null>(null);
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  protected readonly tone = auditTone;
  private request: Subscription | null = null;

  constructor() {
    // New entries appear after every change made on this claim.
    effect(() => {
      this.store.version();
      untracked(() => this.load(this.page()));
    });
  }

  protected linkOf(entry: AuditEntry): DetailTab | null {
    return entry.relatedEntityId ? relatedTab(entry) : null;
  }

  protected changePage(event: PageEvent): void {
    this.load(event.pageIndex + 1);
  }

  load(page: number): void {
    const claimId = this.store.claimId();
    if (!claimId) {
      return;
    }
    this.page.set(page);
    this.state.set('loading');
    this.request?.unsubscribe(); // a newer page request replaces an older one
    this.request = this.claimsApi.listAudit(claimId, page, PAGE_SIZE).subscribe({
      next: (result) => {
        this.result.set(result);
        this.state.set('ready');
      },
      error: () => this.state.set('error'),
    });
  }
}
