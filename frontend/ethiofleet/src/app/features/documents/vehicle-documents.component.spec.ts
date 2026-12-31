import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, of } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import {
  UploadVehicleDocumentRequest,
  VehicleDocument,
  VehicleDocumentPage,
  VehicleDocumentStatus,
  VehicleDocumentType,
} from '../../core/documents/vehicle-document.models';
import { VehicleDocumentService } from '../../core/documents/vehicle-document.service';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';
import { VehicleDocumentsComponent } from './vehicle-documents.component';

describe('VehicleDocumentsComponent', () => {
  it('loads documents for the selected vehicle', async () => {
    const { fixture, calls } = await createFixture();
    expect(calls.listRequests).toHaveLength(0);

    await selectVehicle(fixture);

    expect(calls.listRequests).toEqual([{ vehicleId: 'vehicle-1', page: 1, pageSize: 20 }]);
    expect(fixture.nativeElement.textContent).toContain('Insurance policy');
    expect(fixture.nativeElement.textContent).toContain('Active');
  });

  it('keeps document reading available while restricting upload and archive to owners', async () => {
    const { fixture } = await createFixture(false);
    await selectVehicle(fixture);

    expect(fixture.nativeElement.querySelector('.page-header button')).toBeNull();
    expect(fixture.nativeElement.querySelector('[aria-label="Archive Insurance policy"]')).toBeNull();
    expect(fixture.nativeElement.querySelector('[aria-label="Download policy.pdf"]')).not.toBeNull();
  });

  it('archives a document and announces the result', async () => {
    const { fixture, calls } = await createFixture();
    await selectVehicle(fixture);

    (fixture.nativeElement.querySelector(
      '[aria-label="Archive Insurance policy"]',
    ) as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(calls.archivedIds).toEqual(['document-1']);
    expect(fixture.nativeElement.textContent).toContain('Archived "Insurance policy".');
  });

  it('validates expiry dates before uploading and sends valid metadata with the file', async () => {
    const { fixture, calls } = await createFixture();
    await selectVehicle(fixture);
    const uploadButton = fixture.nativeElement.querySelector(
      '.page-header button',
    ) as HTMLButtonElement;
    uploadButton.click();
    await fixture.whenStable();
    fixture.detectChanges();
    expect(document.activeElement).toBe(
      fixture.nativeElement.querySelector('#document-upload-heading'),
    );

    updateInput(fixture, 'input[name="documentName"]', 'Insurance renewal');
    updateInput(fixture, 'input[name="issuedOn"]', '2027-01-01');
    updateInput(fixture, 'input[name="expiresOn"]', '2026-12-31');
    selectFile(fixture, new File(['policy'], 'renewal.pdf', { type: 'application/pdf' }));
    submitUpload(fixture);

    expect(calls.uploadRequests).toHaveLength(0);
    expect(fixture.nativeElement.textContent).toContain('Expiry date cannot be earlier than issue date.');
    const expiry = fixture.nativeElement.querySelector(
      'input[name="expiresOn"]',
    ) as HTMLInputElement;
    expect(expiry.getAttribute('aria-invalid')).toBe('true');
    expect(expiry.getAttribute('aria-describedby')).toBe('document-date-error');

    updateInput(fixture, 'input[name="expiresOn"]', '2028-01-01');
    submitUpload(fixture);

    expect(calls.uploadRequests).toHaveLength(1);
    expect(calls.uploadRequests[0]).toMatchObject({
      vehicleId: 'vehicle-1',
      type: VehicleDocumentType.Insurance,
      name: 'Insurance renewal',
      issuedOn: '2027-01-01',
      expiresOn: '2028-01-01',
      file: expect.objectContaining({ name: 'renewal.pdf' }),
    });
    expect(fixture.nativeElement.textContent).toContain('Vehicle document uploaded.');
    expect(document.activeElement).toBe(uploadButton);
  });

  it('rejects files larger than the API limit without sending an upload', async () => {
    const { fixture, calls } = await createFixture();
    await selectVehicle(fixture);
    (fixture.nativeElement.querySelector('.page-header button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    const oversizedFile = new File(['x'], 'large.bin');
    Object.defineProperty(oversizedFile, 'size', { value: 50 * 1024 * 1024 + 1 });
    selectFile(fixture, oversizedFile);

    expect(calls.uploadRequests).toHaveLength(0);
    expect(fixture.nativeElement.textContent).toContain('Choose a file 50 MB or smaller.');
  });
});

interface DocumentSources {
  vehicles?: () => Observable<VehiclePage>;
  documents?: () => Observable<VehicleDocumentPage>;
}

async function createFixture(isCompanyOwner = true, sources: DocumentSources = {}): Promise<{
  fixture: ComponentFixture<VehicleDocumentsComponent>;
  calls: {
    listRequests: { vehicleId: string; page: number; pageSize: number }[];
    uploadRequests: UploadVehicleDocumentRequest[];
    archivedIds: string[];
  };
}> {
  const calls = {
    listRequests: [] as { vehicleId: string; page: number; pageSize: number }[],
    uploadRequests: [] as UploadVehicleDocumentRequest[],
    archivedIds: [] as string[],
  };
  const vehicleDocumentServiceStub = {
    list: (vehicleId: string, page: number, pageSize: number) => {
      calls.listRequests.push({ vehicleId, page, pageSize });
      return (sources.documents ?? (() => of(documentPage())))();
    },
    upload: (request: UploadVehicleDocumentRequest) => {
      calls.uploadRequests.push(request);
      return of(documentResponse());
    },
    download: () => of(new Blob(['policy'])),
    archive: (id: string) => {
      calls.archivedIds.push(id);
      return of(undefined);
    },
  };
  const vehicleServiceStub = {
    list: () => (sources.vehicles ?? (() => of(vehiclePage())))(),
  };

  await TestBed.configureTestingModule({
    imports: [VehicleDocumentsComponent],
    providers: [
      { provide: VehicleDocumentService, useValue: vehicleDocumentServiceStub },
      { provide: VehicleService, useValue: vehicleServiceStub },
      {
        provide: AuthService,
        useValue: {
          currentSession: () =>
            isCompanyOwner ? { user: { roles: ['CompanyOwner'] } } : { user: { roles: ['FleetManager'] } },
        },
      },
    ],
  }).compileComponents();

  const fixture = TestBed.createComponent(VehicleDocumentsComponent);
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, calls };
}

async function selectVehicle(fixture: ComponentFixture<VehicleDocumentsComponent>): Promise<void> {
  const select = fixture.nativeElement.querySelector(
    'select[name="selectedVehicleId"]',
  ) as HTMLSelectElement;
  select.value = 'vehicle-1';
  select.dispatchEvent(new Event('change', { bubbles: true }));
  await fixture.whenStable();
  fixture.detectChanges();
}

function updateInput(
  fixture: ComponentFixture<VehicleDocumentsComponent>,
  selector: string,
  value: string,
): void {
  const input = fixture.nativeElement.querySelector(selector) as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event('input', { bubbles: true }));
  fixture.detectChanges();
}

function selectFile(
  fixture: ComponentFixture<VehicleDocumentsComponent>,
  file: File,
): void {
  const input = fixture.nativeElement.querySelector(
    'input[name="documentFile"]',
  ) as HTMLInputElement;
  Object.defineProperty(input, 'files', { value: [file], configurable: true });
  input.dispatchEvent(new Event('change', { bubbles: true }));
  fixture.detectChanges();
}

function submitUpload(fixture: ComponentFixture<VehicleDocumentsComponent>): void {
  const form = fixture.nativeElement.querySelector(
    '.vehicle-form-section form',
  ) as HTMLFormElement;
  form.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
  fixture.detectChanges();
}

function documentPage(): VehicleDocumentPage {
  return {
    items: [documentResponse()],
    page: 1,
    pageSize: 20,
    totalCount: 1,
  };
}

function documentResponse(): VehicleDocument {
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
    status: VehicleDocumentStatus.Active,
    isExpired: false,
    checksumSha256: null,
    createdAt: '2026-01-01T00:00:00Z',
  };
}

function vehiclePage(): VehiclePage {
  return {
    items: [
      {
        id: 'vehicle-1',
        organizationId: 'organization-1',
        plateNumber: 'ET-0148',
        make: 'Isuzu',
        model: 'NPR',
        year: 2021,
        type: 4,
        fuelType: 2,
        currentMileage: 48000,
        vin: null,
        status: 1,
        purchaseDate: null,
        currencyCode: 'ETB',
        createdAt: '2026-01-01T00:00:00Z',
        updatedAt: '2026-01-01T00:00:00Z',
      },
    ],
    page: 1,
    pageSize: 50,
    totalCount: 1,
  };
}
