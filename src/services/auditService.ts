import http from './http';
import type { AuditLogEntry, CreateAuditLogInput } from '../shared/types/audit';

export const auditService = {
  async log(input: CreateAuditLogInput): Promise<AuditLogEntry> {
    const response = await http.post<AuditLogEntry>('/auditLogs', {
      ...input,
      timestamp: new Date().toISOString(),
    });
    return response.data;
  },
};

export default auditService;
