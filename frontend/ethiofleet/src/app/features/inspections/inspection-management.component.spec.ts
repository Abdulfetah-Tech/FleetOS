import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import { InspectionResult, InspectionStatus } from '../../core/inspections/inspection.models';
import { InspectionManagementComponent } from './inspection-management.component';

describe('InspectionManagementComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    window.sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [InspectionManagementComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: 'http://api.test/api/v1' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    window.sessionStorage.clear();
  });

  it('loads and displays inspections with status and out-of-service badge', () => {
    const fixture = TestBed.createComponent(InspectionManagementComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/vehicles?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/inspections?page=1&pageSize=20').flush({
      items: [
        {
          id: 'insp-1',
          organizationId: 'org-1',
          vehicleId: 'veh-1',
          vehiclePlateNumber: 'ET-3-12345',
          inspectorUserId: 'user-1',
          inspectedAt: '2026-12-01T08:00:00Z',
          odometer: 12000,
          checklistVersion: 'v1.0',
          checklistItems: [{ key: 'brakes', label: 'Brakes', isCritical: true }],
          responses: [{ key: 'brakes', result: InspectionResult.Fail, notes: 'Low fluid' }],
          status: InspectionStatus.Failed,
          requiresVehicleOutOfService: true,
          completedAt: '2026-12-01T08:15:00Z',
          notes: null,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('ET-3-12345');
    expect(text).toContain('Failed');
    expect(text).toContain('Out of service');
  });

  it('completes an in-progress inspection', () => {
    const fixture = TestBed.createComponent(InspectionManagementComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/vehicles?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/inspections?page=1&pageSize=20').flush({
      items: [
        {
          id: 'insp-2',
          organizationId: 'org-1',
          vehicleId: 'veh-1',
          vehiclePlateNumber: 'ET-3-99999',
          inspectorUserId: 'user-1',
          inspectedAt: '2026-12-01T08:00:00Z',
          odometer: 5000,
          checklistVersion: 'v1.0',
          checklistItems: [{ key: 'brakes', label: 'Brakes', isCritical: true }],
          responses: [],
          status: InspectionStatus.InProgress,
          requiresVehicleOutOfService: false,
          completedAt: null,
          notes: null,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    fixture.detectChanges();

    const completeBtn = fixture.nativeElement.querySelector('tbody .text-button') as HTMLButtonElement;
    completeBtn.click();
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Complete inspection — ET-3-99999');

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    const completeReq = http.expectOne('http://api.test/api/v1/inspections/insp-2/complete');
    expect(completeReq.request.method).toBe('POST');
    completeReq.flush({
      id: 'insp-2',
      organizationId: 'org-1',
      vehicleId: 'veh-1',
      vehiclePlateNumber: 'ET-3-99999',
      inspectorUserId: 'user-1',
      inspectedAt: '2026-12-01T08:00:00Z',
      odometer: 5000,
      checklistVersion: 'v1.0',
      checklistItems: [{ key: 'brakes', label: 'Brakes', isCritical: true }],
      responses: [{ key: 'brakes', result: InspectionResult.Pass, notes: null }],
      status: InspectionStatus.Passed,
      requiresVehicleOutOfService: false,
      completedAt: '2026-12-01T09:00:00Z',
      notes: null,
    });

    http.expectOne('http://api.test/api/v1/inspections?page=1&pageSize=20').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Completed inspection for ET-3-99999 (Passed).');
  });
});
