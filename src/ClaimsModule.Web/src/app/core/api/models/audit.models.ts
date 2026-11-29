export interface AuditEntry {
  auditLogId: string;
  eventType: string;
  description: string;
  oldValue: string | null;
  newValue: string | null;
  relatedEntityId: string | null;
  relatedEntityType: string | null;
  correlationId: string;
  createdAt: string;
  createdByUserId: string | null;
}
