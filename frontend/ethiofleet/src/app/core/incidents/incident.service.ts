import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import {
  CreateIncidentRequest,
  Incident,
  IncidentPage,
  IncidentStatus,
  UpdateIncidentStatusRequest,
} from './incident.models';

@Injectable({ providedIn: 'root' })
export class IncidentService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly incidentsUrl = `${this.apiBaseUrl}/incidents`;

  list(
    page: number,
    pageSize: number,
    vehicleId: string | null = null,
    status: IncidentStatus | null = null,
  ): Observable<IncidentPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (vehicleId) {
      params = params.set('vehicleId', vehicleId);
    }
    if (status !== null) {
      params = params.set('status', status);
    }
    return this.http.get<IncidentPage>(this.incidentsUrl, { params });
  }

  get(id: string): Observable<Incident> {
    return this.http.get<Incident>(`${this.incidentsUrl}/${encodeURIComponent(id)}`);
  }

  create(request: CreateIncidentRequest): Observable<Incident> {
    return this.http.post<Incident>(this.incidentsUrl, request);
  }

  updateStatus(id: string, request: UpdateIncidentStatusRequest): Observable<Incident> {
    return this.http.patch<Incident>(
      `${this.incidentsUrl}/${encodeURIComponent(id)}/status`,
      request,
    );
  }
}
