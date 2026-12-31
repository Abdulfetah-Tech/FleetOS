export interface AuditLog {
  id: string;
  organizationId: string;
  userId: string | null;
  action: string;
  entityType: string;
  entityId: string;
  occurredAt: string;
  succeeded: boolean;
  ipAddress: string | null;
  metadataJson: string | null;
}

export interface AuditLogPage {
  items: AuditLog[];
  page: number;
  pageSize: number;
  totalCount: number;
}
