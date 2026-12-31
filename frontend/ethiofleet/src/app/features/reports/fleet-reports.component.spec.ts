import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import { FleetReportsComponent } from './fleet-reports.component';

describe('FleetReportsComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [FleetReportsComponent],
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
  });

  it('loads and renders currency costs, vehicle costs, and utilization', () => {
    const fixture = TestBed.createComponent(FleetReportsComponent);
    fixture.detectChanges();

    const req = http.expectOne((r) => r.url === 'http://api.test/api/v1/reports/fleet');
    req.flush({
      from: '2026-11-01T00:00:00Z',
      to: '2026-12-01T23:59:59Z',
      costsByCurrency: [
        { currencyCode: 'ETB', fuelCost: 5000, maintenanceCost: 2500, totalCost: 7500 },
      ],
      vehicleCosts: [
        {
          vehicleId: 'v1',
          plateNumber: 'ET-3-10101',
          currencyCode: 'ETB',
          fuelCost: 5000,
          maintenanceCost: 2500,
          fuelRecordCount: 4,
          maintenanceRecordCount: 1,
        },
      ],
      utilization: [{ vehicleId: 'v1', plateNumber: 'ET-3-10101', completedTrips: 8, distanceKm: 640 }],
    });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('7,500.00 ETB');
    expect(text).toContain('ET-3-10101');
    expect(text).toContain('640');
  });
});
