import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../api/api-config';
import { VehicleDocumentService } from './vehicle-document.service';
import { VehicleDocumentType } from './vehicle-document.models';

describe('VehicleDocumentService', () => {
  let service: VehicleDocumentService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: 'http://api.test/api/v1' },
      ],
    });
    service = TestBed.inject(VehicleDocumentService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists documents for a vehicle with pagination', () => {
    service.list('vehicle-1', 2, 20).subscribe();
    const request = http.expectOne(
      'http://api.test/api/v1/vehicle-documents?vehicleId=vehicle-1&page=2&pageSize=20',
    );
    expect(request.request.method).toBe('GET');
    request.flush({ items: [], page: 2, pageSize: 20, totalCount: 0 });
  });

  it('uploads metadata and the selected file as multipart form data', () => {
    const file = new File(['policy'], 'policy.pdf', { type: 'application/pdf' });
    service
      .upload({
        vehicleId: 'vehicle-1',
        type: VehicleDocumentType.Insurance,
        name: 'Insurance policy',
        issuedOn: '2026-01-01',
        expiresOn: '2027-01-01',
        file,
      })
      .subscribe();

    const request = http.expectOne('http://api.test/api/v1/vehicle-documents');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeInstanceOf(FormData);
    expect(request.request.body.get('VehicleId')).toBe('vehicle-1');
    expect(request.request.body.get('Type')).toBe('1');
    expect(request.request.body.get('Name')).toBe('Insurance policy');
    expect((request.request.body.get('file') as File).name).toBe(file.name);
    request.flush(documentResponse());
  });

  it('downloads and archives documents through their resource endpoints', () => {
    service.download('document-1').subscribe();
    const download = http.expectOne(
      'http://api.test/api/v1/vehicle-documents/document-1/content',
    );
    expect(download.request.responseType).toBe('blob');
    download.flush(new Blob(['policy']));

    service.archive('document-1').subscribe();
    const archive = http.expectOne('http://api.test/api/v1/vehicle-documents/document-1');
    expect(archive.request.method).toBe('DELETE');
    archive.flush(null);
  });
});

function documentResponse() {
  return {
    id: 'document-1',
    organizationId: 'organization-1',
    vehicleId: 'vehicle-1',
    type: VehicleDocumentType.Insurance,
    name: 'Insurance policy',
    fileName: 'policy.pdf',
    mediaType: 'application/pdf',
    fileSizeBytes: 1024,
    issuedOn: '2026-01-01',
    expiresOn: '2027-01-01',
    status: 1,
    isExpired: false,
    checksumSha256: null,
    createdAt: '2026-01-01T00:00:00Z',
  };
}
