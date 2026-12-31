import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import {
  CompleteInspectionRequest,
  CreateInspectionRequest,
  Inspection,
  InspectionPage,
} from './inspection.models';

@Injectable({ providedIn: 'root' })
export class InspectionService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly inspectionsUrl = `${this.apiBaseUrl}/inspections`;

  list(page: number, pageSize: number, vehicleId: string | null = null): Observable<InspectionPage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (vehicleId) {
      params = params.set('vehicleId', vehicleId);
    }
    return this.http.get<InspectionPage>(this.inspectionsUrl, { params });
  }

  get(id: string): Observable<Inspection> {
    return this.http.get<Inspection>(`${this.inspectionsUrl}/${encodeURIComponent(id)}`);
  }

  create(request: CreateInspectionRequest): Observable<Inspection> {
    return this.http.post<Inspection>(this.inspectionsUrl, request);
  }

  complete(id: string, request: CompleteInspectionRequest): Observable<Inspection> {
    return this.http.post<Inspection>(
      `${this.inspectionsUrl}/${encodeURIComponent(id)}/complete`,
      request,
    );
  }
}
