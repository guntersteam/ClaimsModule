import { HttpEventType } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MAT_DIALOG_DATA, MatDialogModule, MatDialogRef } from '@angular/material/dialog';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { Subscription } from 'rxjs';
import { ApiError } from '../../../core/api/api-error';
import { ClaimDocument, DOCUMENT_TYPES, DocumentType } from '../../../core/api/api.models';
import { DocumentsApi } from '../../../core/api/documents-api.service';
import { FileSizePipe, HumanizePipe } from '../../../shared/pipes';
import { DOCUMENT_ACCEPT, documentProblem } from '../claim-detail.logic';

export interface UploadDocumentDialogData {
  claimId: string;
}

/** Document limit for notes (DocumentRules.MaxNotesLength). */
const MAX_NOTES = 500;

/** [S] §11.3 tab 4 upload: file picker, document type, notes; multipart upload with a progress indicator. */
@Component({
  selector: 'app-upload-document-dialog',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ReactiveFormsModule,
    MatButtonModule,
    MatDialogModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    FileSizePipe,
    HumanizePipe,
  ],
  template: `
    <h2 mat-dialog-title>Upload document</h2>
    <mat-dialog-content>
      <form [formGroup]="form" class="form">
        <div class="file-row">
          <input #fileInput type="file" class="visually-hidden" [accept]="accept" (change)="pick(fileInput.files)" data-testid="document-file" id="document-file" />
          <button mat-stroked-button type="button" (click)="fileInput.click()" [disabled]="uploading()">
            <mat-icon>attach_file</mat-icon>
            Choose file
          </button>
          @if (file(); as chosen) {
            <span data-testid="chosen-file">{{ chosen.name }} · {{ chosen.size | fileSize }}</span>
          } @else {
            <span class="muted">PDF, JPEG, PNG, DOCX, XLSX, TXT or CSV · up to 50 MB</span>
          }
        </div>
        @if (fileError()) {
          <p class="error" role="alert">{{ fileError() }}</p>
        }

        <mat-form-field class="full-width">
          <mat-label>Document type</mat-label>
          <mat-select formControlName="documentType" required data-testid="document-type">
            @for (type of documentTypes; track type) {
              <mat-option [value]="type">{{ type | humanize }}</mat-option>
            }
          </mat-select>
        </mat-form-field>
        <mat-form-field class="full-width">
          <mat-label>Notes (optional)</mat-label>
          <textarea matInput formControlName="notes" rows="2" [maxlength]="maxNotes"></textarea>
        </mat-form-field>
      </form>

      @if (uploading()) {
        <mat-progress-bar
          [mode]="progress() === null ? 'indeterminate' : 'determinate'"
          [value]="progress() ?? 0"
          aria-label="Upload progress"
          data-testid="upload-progress"
        />
        <p class="muted">{{ progress() === null ? 'Uploading…' : 'Uploading… ' + progress() + '%' }}</p>
      }
    </mat-dialog-content>
    <mat-dialog-actions align="end">
      <button mat-button type="button" (click)="cancel()">Cancel</button>
      <button mat-flat-button type="button" [disabled]="!file() || !!fileError() || uploading() || form.invalid" (click)="upload()" data-testid="upload-submit">
        Upload
      </button>
    </mat-dialog-actions>
  `,
  styles: `
    .file-row {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 12px;
      margin-bottom: 16px;
    }
    .error {
      color: var(--mat-sys-error);
    }
    mat-dialog-content {
      min-width: min(460px, 85vw);
    }
  `,
})
export class UploadDocumentDialogComponent {
  private readonly data = inject<UploadDocumentDialogData>(MAT_DIALOG_DATA);
  private readonly dialogRef = inject<MatDialogRef<UploadDocumentDialogComponent, ClaimDocument>>(MatDialogRef);
  private readonly documentsApi = inject(DocumentsApi);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly accept = DOCUMENT_ACCEPT;
  protected readonly documentTypes = DOCUMENT_TYPES;
  protected readonly maxNotes = MAX_NOTES;
  protected readonly file = signal<File | null>(null);
  protected readonly fileError = signal<string | null>(null);
  protected readonly uploading = signal(false);
  protected readonly progress = signal<number | null>(null);
  private upload$: Subscription | null = null;

  private readonly fb = inject(NonNullableFormBuilder);
  protected readonly form = this.fb.group({
    documentType: this.fb.control<DocumentType>('Other', Validators.required),
    notes: this.fb.control('', Validators.maxLength(MAX_NOTES)),
  });

  protected pick(files: FileList | null): void {
    const file = files?.item(0) ?? null;
    this.file.set(file);
    this.fileError.set(file ? documentProblem(file) : null);
  }

  protected upload(): void {
    const file = this.file();
    if (!file || this.fileError()) {
      return;
    }
    this.uploading.set(true);
    this.progress.set(null);
    const { documentType, notes } = this.form.getRawValue();
    this.upload$ = this.documentsApi
      .upload(this.data.claimId, { file, documentType, notes: notes.trim() || null })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (event) => {
          if (event.type === HttpEventType.UploadProgress && event.total) {
            this.progress.set(Math.round((100 * event.loaded) / event.total));
          } else if (event.type === HttpEventType.Response && event.body) {
            this.dialogRef.close(event.body);
          }
        },
        error: (error: ApiError) => {
          this.uploading.set(false);
          if (error.status === 422) {
            this.fileError.set(error.messages[0] ?? error.message);
          }
        },
      });
  }

  protected cancel(): void {
    this.upload$?.unsubscribe();
    this.dialogRef.close();
  }
}
