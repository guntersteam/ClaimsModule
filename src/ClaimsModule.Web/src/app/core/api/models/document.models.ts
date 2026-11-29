export type DocumentType = 'PoliceReport' | 'MedicalReport' | 'Invoice' | 'Other';
export const DOCUMENT_TYPES: readonly DocumentType[] = ['PoliceReport', 'MedicalReport', 'Invoice', 'Other'];

export interface ClaimDocument {
  documentId: string;
  documentType: DocumentType;
  documentName: string;
  contentType: string;
  fileSizeBytes: number;
  uploadedAt: string;
  uploadedByUserId: string;
  notes: string | null;
  downloadUrl: string | null;
}

export interface UploadDocumentRequest {
  file: File;
  documentType: DocumentType;
  notes: string | null;
}
