import { HttpClient, HttpEvent } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from './api-config';
import { ClaimDocument, UploadDocumentRequest } from './api.models';

/** Bytes are never proxied: downloads use the URL the API issues. */
@Injectable({ providedIn: 'root' })
export class DocumentsApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  list(claimId: string): Observable<ClaimDocument[]> {
    return this.http.get<ClaimDocument[]>(this.url(claimId));
  }

  upload(claimId: string, request: UploadDocumentRequest): Observable<HttpEvent<ClaimDocument>> {
    const form = new FormData();
    form.append('file', request.file, request.file.name);
    form.append('documentType', request.documentType);
    if (request.notes) {
      form.append('notes', request.notes);
    }
    return this.http.post<ClaimDocument>(this.url(claimId), form, { reportProgress: true, observe: 'events' });
  }

  private url(claimId: string): string {
    return `${this.baseUrl}/claims/${claimId}/documents`;
  }
}
