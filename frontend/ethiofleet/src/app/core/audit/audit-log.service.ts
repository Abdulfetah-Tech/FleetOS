import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import { AuditLogPage } from './audit-log.models';

@Injectable({ providedIn: 'root' })
export class AuditLogService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly auditLogsUrl = `${this.apiBaseUrl}/audit-logs`;

  list(
    page: number,
    pageSize: number,
    entityType: string | null = null,
    action: string | null = null,
  ): Observable<AuditLogPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (entityType?.trim()) {
      params = params.set('entityType', entityType.trim());
    }
    if (action?.trim()) {
      params = params.set('action', action.trim());
    }
    return this.http.get<AuditLogPage>(this.auditLogsUrl, { params });
  }
}
