import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, effect, inject, input, signal, untracked } from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatDialog } from '@angular/material/dialog';
import { MatIconModule } from '@angular/material/icon';
import { MatTableModule } from '@angular/material/table';
import { ClaimDocument } from '../../../core/api/api.models';
import { DocumentsApi } from '../../../core/api/documents-api.service';
import { NotificationService } from '../../../core/http/notification.service';
import { StatePanelComponent } from '../../../shared/components/state-panel.component';
import { FileSizePipe, HumanizePipe, UserNamePipe } from '../../../shared/pipes';
import { ClaimDetailStore } from '../claim-detail.store';
import { UploadDocumentDialogComponent, UploadDocumentDialogData } from './upload-document-dialog.component';

/** Read URLs live for 1 hour ([S] §13); re-fetch the list before a download once they are older than this. */
const URL_REFRESH_AFTER_MS = 50 * 60 * 1000;

/**
 * [S] §11.3 tab 4: uploaded documents (name, type, date, uploader, size). Download opens the API-issued read URL
 * (SAS, or the signed local URL) in a new tab — bytes never go through the app. Upload opens the upload dialog.
 */
@Component({
  selector: 'app-documents-tab',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [DatePipe, MatButtonModule, MatIconModule, MatTableModule, StatePanelComponent, FileSizePipe, HumanizePipe, UserNamePipe],
  template: `
    <section class="card">
      <div class="heading">
        <h2>Documents</h2>
        <button mat-flat-button type="button" (click)="openUpload()" data-testid="upload-document">
          <mat-icon>upload_file</mat-icon>
          Upload document
        </button>
      </div>

      @switch (state()) {
        @case ('loading') {
          <app-state-panel state="loading" message="Loading documents…" />
        }
        @case ('error') {
          <app-state-panel state="error" message="Documents could not be loaded." (retry)="load()" />
        }
        @default {
          @if (documents().length) {
            <div class="table-scroll">
              <table mat-table [dataSource]="documents()" aria-label="Documents">
                <ng-container matColumnDef="name">
                  <th mat-header-cell *matHeaderCellDef scope="col">Name</th>
                  <td mat-cell *matCellDef="let doc">{{ doc.documentName }}</td>
                </ng-container>
                <ng-container matColumnDef="type">
                  <th mat-header-cell *matHeaderCellDef scope="col">Type</th>
                  <td mat-cell *matCellDef="let doc">{{ doc.documentType | humanize }}</td>
                </ng-container>
                <ng-container matColumnDef="uploaded">
                  <th mat-header-cell *matHeaderCellDef scope="col">Uploaded</th>
                  <td mat-cell *matCellDef="let doc">{{ doc.uploadedAt | date: 'short' }}</td>
                </ng-container>
                <ng-container matColumnDef="uploader">
                  <th mat-header-cell *matHeaderCellDef scope="col">Uploader</th>
                  <td mat-cell *matCellDef="let doc">{{ doc.uploadedByUserId | userName }}</td>
                </ng-container>
                <ng-container matColumnDef="size">
                  <th mat-header-cell *matHeaderCellDef scope="col">Size</th>
                  <td mat-cell *matCellDef="let doc">{{ doc.fileSizeBytes | fileSize }}</td>
                </ng-container>
                <ng-container matColumnDef="actions">
                  <th mat-header-cell *matHeaderCellDef scope="col"><span class="visually-hidden">Actions</span></th>
                  <td mat-cell *matCellDef="let doc" class="actions">
                    <button mat-button type="button" [disabled]="!doc.downloadUrl" (click)="download(doc)" [attr.data-testid]="'download-' + doc.documentId">
                      <mat-icon>open_in_new</mat-icon>
                      Download
                    </button>
                  </td>
                </ng-container>
                <tr mat-header-row *matHeaderRowDef="columns"></tr>
                <tr mat-row *matRowDef="let doc; columns: columns" [class.highlight]="doc.documentId === highlight()"></tr>
              </table>
            </div>
          } @else {
            <app-state-panel state="empty" message="No documents uploaded yet." />
          }
        }
      }
    </section>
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
    table {
      width: 100%;
      min-width: 720px;
    }
    .actions {
      text-align: right;
    }
    .highlight {
      background: var(--tone-info-bg);
    }
  `,
})
export class DocumentsTabComponent {
  readonly highlight = input<string | null>(null);

  private readonly store = inject(ClaimDetailStore);
  private readonly documentsApi = inject(DocumentsApi);
  private readonly dialog = inject(MatDialog);
  private readonly notifications = inject(NotificationService);

  protected readonly columns = ['name', 'type', 'uploaded', 'uploader', 'size', 'actions'];
  protected readonly documents = signal<ClaimDocument[]>([]);
  protected readonly state = signal<'loading' | 'ready' | 'error'>('loading');
  private loadedAt = 0;

  constructor() {
    // Fresh read URLs whenever the tab is shown and after every change to the claim.
    effect(() => {
      this.store.version();
      untracked(() => this.load());
    });
  }

  load(): void {
    const claimId = this.store.claimId();
    if (!claimId) {
      return;
    }
    if (!this.documents().length) {
      this.state.set('loading');
    }
    this.documentsApi.list(claimId).subscribe({
      next: (documents) => {
        this.documents.set(documents);
        this.state.set('ready');
        this.loadedAt = Date.now();
      },
      error: () => this.state.set(this.documents().length ? 'ready' : 'error'),
    });
  }

  protected openUpload(): void {
    const claimId = this.store.claimId();
    if (!claimId) {
      return;
    }
    this.dialog
      .open<UploadDocumentDialogComponent, UploadDocumentDialogData, ClaimDocument>(UploadDocumentDialogComponent, {
        data: { claimId },
        disableClose: true,
      })
      .afterClosed()
      .subscribe((document) => {
        if (document) {
          this.notifications.success(`${document.documentName} uploaded.`);
          this.store.changedElsewhere();
        }
      });
  }

  /** Opens the read URL in a new tab; refreshes the URL first if it may have expired (gap G-4). */
  protected download(document: ClaimDocument): void {
    if (Date.now() - this.loadedAt < URL_REFRESH_AFTER_MS && document.downloadUrl) {
      window.open(document.downloadUrl, '_blank', 'noopener');
      return;
    }
    // Open the tab synchronously (popup blockers), then point it at the fresh URL.
    const tab = window.open('', '_blank');
    const claimId = this.store.claimId();
    if (!claimId) {
      tab?.close();
      return;
    }
    this.documentsApi.list(claimId).subscribe({
      next: (documents) => {
        this.documents.set(documents);
        this.loadedAt = Date.now();
        const fresh = documents.find((d) => d.documentId === document.documentId)?.downloadUrl;
        if (tab && fresh) {
          tab.opener = null;
          tab.location.href = fresh;
        } else {
          tab?.close();
        }
      },
      error: () => tab?.close(),
    });
  }
}
