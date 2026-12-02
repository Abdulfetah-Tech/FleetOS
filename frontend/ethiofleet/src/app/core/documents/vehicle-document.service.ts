import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import {
  UploadVehicleDocumentRequest,
  VehicleDocument,
  VehicleDocumentPage,
} from './vehicle-document.models';

@Injectable({ providedIn: 'root' })
export class VehicleDocumentService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly documentsUrl = `${this.apiBaseUrl}/vehicle-documents`;

  list(vehicleId: string, page: number, pageSize: number): Observable<VehicleDocumentPage> {
    const params = new HttpParams()
      .set('vehicleId', vehicleId)
      .set('page', page)
      .set('pageSize', pageSize);
    return this.http.get<VehicleDocumentPage>(this.documentsUrl, { params });
  }

  upload(request: UploadVehicleDocumentRequest): Observable<VehicleDocument> {
    const formData = new FormData();
    formData.set('VehicleId', request.vehicleId);
    formData.set('Type', String(request.type));
    formData.set('Name', request.name);
    if (request.issuedOn) {
      formData.set('IssuedOn', request.issuedOn);
    }
    if (request.expiresOn) {
      formData.set('ExpiresOn', request.expiresOn);
    }
    formData.set('file', request.file, request.file.name);
    return this.http.post<VehicleDocument>(this.documentsUrl, formData);
  }

  download(id: string): Observable<Blob> {
    return this.http.get(`${this.documentsUrl}/${encodeURIComponent(id)}/content`, {
      responseType: 'blob',
    });
  }

  archive(id: string): Observable<void> {
    return this.http.delete<void>(`${this.documentsUrl}/${encodeURIComponent(id)}`);
  }
}
