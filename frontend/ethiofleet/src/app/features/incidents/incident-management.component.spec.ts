import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import {
  IncidentSeverity,
  IncidentStatus,
  IncidentType,
} from '../../core/incidents/incident.models';
import { IncidentManagementComponent } from './incident-management.component';

describe('IncidentManagementComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    window.sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [IncidentManagementComponent],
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

  it('hides report and status actions from non-owners', () => {
    window.sessionStorage.setItem(
      'ethiofleet.session',
      JSON.stringify(sessionWithRoles(['FleetManager'])),
    );
    const fixture = TestBed.createComponent(IncidentManagementComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/vehicles?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/drivers?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/incidents?page=1&pageSize=20').flush({
      items: [
        {
          id: 'inc-1',
          organizationId: 'org-1',
          vehicleId: 'veh-1',
          vehiclePlateNumber: 'ET-3-55555',
          driverId: null,
          driverName: null,
          type: IncidentType.Mechanical,
          severity: IncidentSeverity.High,
          occurredAt: '2026-12-01T10:00:00Z',
          location: 'Bole Road',
          description: 'Engine overheating',
          estimatedCost: 2500,
          actualCost: null,
          currencyCode: 'ETB',
          status: IncidentStatus.Open,
          resolutionNotes: null,
          resolvedAt: null,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('ET-3-55555');
    expect(text).toContain('Bole Road');
    expect(text).not.toContain('Report incident');
    expect(text).not.toContain('Update status');
  });

  it('shows report button for CompanyOwner and validates required fields', () => {
    window.sessionStorage.setItem(
      'ethiofleet.session',
      JSON.stringify(sessionWithRoles(['CompanyOwner'])),
    );
    const fixture = TestBed.createComponent(IncidentManagementComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/vehicles?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/drivers?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/incidents?page=1&pageSize=20').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
    });
    fixture.detectChanges();

    const reportBtn = fixture.nativeElement.querySelector(
      '.page-header .primary-button',
    ) as HTMLButtonElement;
    reportBtn.click();
    fixture.detectChanges();

    const form = fixture.nativeElement.querySelector('form') as HTMLFormElement;
    form.dispatchEvent(new Event('submit'));
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Select a vehicle.');
    expect(fixture.nativeElement.textContent).toContain('Location is required.');
    expect(fixture.nativeElement.textContent).toContain('Description is required.');
  });
});

function sessionWithRoles(roles: string[]) {
  return {
    user: { id: 'u1', email: 'test@ethiofleet.et', organizationId: 'org-1', roles },
    tokens: {
      accessToken: 'token',
      expiresAt: '2026-12-31T23:59:59Z',
      refreshToken: 'refresh',
    },
  };
}
