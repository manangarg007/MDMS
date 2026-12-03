export type AuditLogStatus = 'success' | 'failed';

export interface AuditLog {
  id: string;
  code?: string;
  timestamp: string;
  userId: string;
  userName: string;
  action: string;
  resource: string;
  status: AuditLogStatus;
}

export interface CreateAuditLogInput {
  actorId: string;
  action: string;
  resource: string;
  resourceId: string;
  status: AuditLogStatus;
}

export interface AuditLogEntry extends CreateAuditLogInput {
  id: string;
  timestamp: string;
}
