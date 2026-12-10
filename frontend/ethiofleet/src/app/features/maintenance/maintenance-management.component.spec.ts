import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, Subject, of, throwError } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import {
  CompleteMaintenanceScheduleRequest,
  CreateMaintenanceRecordRequest,
  CreateMaintenanceScheduleRequest,
  MaintenanceRecordPage,
  MaintenanceSchedule,
  MaintenanceSchedulePage,
  MaintenanceScheduleStatus,
  MaintenanceType,
} from '../../core/maintenance/maintenance.models';
import { MaintenanceService } from '../../core/maintenance/maintenance.service';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';
import { MaintenanceManagementComponent } from './maintenance-management.component';

describe('MaintenanceManagementComponent', () => {
  it('loads maintenance records and schedules on init', async () => {
    const { fixture } = await createFixture();

    expect(fixture.nativeElement.textContent).toContain('AA-2-12345');
    expect(fixture.nativeElement.textContent).toContain('Oil change');
    expect(fixture.nativeElement.textContent).toContain('2000 ETB');
  });

  it('prefills the record odometer, enforces its vehicle minimum, and restores focus after save', async () => {
    const { fixture, calls } = await createFixture();
    const opener = fixture.nativeElement.querySelector(
      '.page-header .primary-button',
    ) as HTMLButtonElement;
    opener.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(document.activeElement).toBe(
      fixture.nativeElement.querySelector('#maintenance-record-form-heading'),
    );

    await updateModel(fixture, 'select[name="recordVehicleId"]', 'veh-1');
    await updateModel(fixture, 'input[name="description"]', 'Oil change');
    fixture.detectChanges();

    const odometer = fixture.nativeElement.querySelector(
      'input[name="odometer"]',
    ) as HTMLInputElement;
    expect(odometer.value).toBe('12550');
    expect(odometer.min).toBe('12550');

    (
      fixture.nativeElement.querySelector('.vehicle-form-section form') as HTMLFormElement
    ).dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();

    expect(calls.recordRequests).toHaveLength(1);
    expect(calls.recordRequests[0].odometer).toBe(12550);
    expect(document.activeElement).toBe(opener);
  });

  it('requires a due date or due mileage and associates the schedule trigger error', async () => {
    const { fixture, calls } = await createFixture();
    (fixture.nativeElement.querySelector('.page-header .secondary-button') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();
    await updateModel(fixture, 'select[name="scheduleVehicleId"]', 'veh-1');
    await updateModel(fixture, 'input[name="scheduleName"]', 'Oil service');
    (
      fixture.nativeElement.querySelector('.vehicle-form-section form') as HTMLFormElement
    ).dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();

    const dueMileage = fixture.nativeElement.querySelector(
      'input[name="nextDueMileage"]',
    ) as HTMLInputElement;
    expect(calls.scheduleRequests).toHaveLength(0);
    expect(dueMileage.getAttribute('aria-invalid')).toBe('true');
    expect(dueMileage.getAttribute('aria-describedby')).toBe('schedule-trigger-error');

    await updateModel(fixture, 'input[name="nextDueMileage"]', 13000);
    (
      fixture.nativeElement.querySelector('.vehicle-form-section form') as HTMLFormElement
    ).dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    fixture.detectChanges();

    expect(calls.scheduleRequests).toHaveLength(1);
    expect(calls.scheduleRequests[0].nextDueMileage).toBe(13000);
  });

  it('starts completion at the greater of current and scheduled mileage and returns focus on cancel', async () => {
    const { fixture } = await createFixture();
    (fixture.nativeElement.querySelector('.tab-bar button:nth-child(2)') as HTMLButtonElement).click();
    fixture.detectChanges();
    const opener = fixture.nativeElement.querySelector(
      '.vehicle-table tbody button',
    ) as HTMLButtonElement;
    opener.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(document.activeElement).toBe(
      fixture.nativeElement.querySelector('#complete-schedule-heading'),
    );
    const mileage = fixture.nativeElement.querySelector(
      'input[name="completedAtMileage"]',
    ) as HTMLInputElement;
    expect(mileage.value).toBe('12550');
    expect(mileage.min).toBe('12550');

    (fixture.nativeElement.querySelector('.form-heading .text-button') as HTMLButtonElement).click();
    fixture.detectChanges();
    expect(document.activeElement).toBe(opener);
  });

  it('keeps read access for fleet managers but hides owner-only maintenance actions', async () => {
    const { fixture } = await createFixture(false);
    (fixture.nativeElement.querySelector('.tab-bar button:nth-child(2)') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.page-header .header-actions')).toBeNull();
    expect(fixture.nativeElement.querySelector('.vehicle-table tbody button')).toBeNull();
    expect(fixture.nativeElement.textContent).toContain('Oil service');
  });

  it('keeps each list busy until its own request finishes', async () => {
    const records = new Subject<MaintenanceRecordPage>();
    const schedules = new Subject<MaintenanceSchedulePage>();
    const { fixture } = await createFixture(true, {
      records: () => records,
      schedules: () => schedules,
    });
    const createButton = fixture.nativeElement.querySelector(
      '.page-header .primary-button',
    ) as HTMLButtonElement;
    expect(createButton.disabled).toBe(true);

    records.next(recordPage());
    records.complete();
    fixture.detectChanges();
    expect(createButton.disabled).toBe(true);

    schedules.next(schedulePage());
    schedules.complete();
    fixture.detectChanges();
    expect(createButton.disabled).toBe(false);
  });

  it('reports and retries vehicle loading errors explicitly', async () => {
    let vehicleCalls = 0;
    const { fixture } = await createFixture(true, {
      vehicles: () => {
        vehicleCalls += 1;
        return vehicleCalls === 1
          ? throwError(
              () =>
                new HttpErrorResponse({
                  status: 503,
                  error: { error: 'Vehicle service unavailable.' },
                }),
            )
          : of(vehiclePage());
      },
    });
    expect(fixture.nativeElement.textContent).toContain('Vehicle service unavailable.');
    (fixture.nativeElement.querySelector('.load-error button') as HTMLButtonElement).click();
    fixture.detectChanges();

    expect(vehicleCalls).toBe(2);
    expect(fixture.nativeElement.querySelector('.load-error')).toBeNull();
  });
});

interface MaintenanceSources {
  records?: () => Observable<MaintenanceRecordPage>;
  schedules?: () => Observable<MaintenanceSchedulePage>;
  vehicles?: () => Observable<VehiclePage>;
}

async function createFixture(
  isCompanyOwner = true,
  sources: MaintenanceSources = {},
): Promise<{
  fixture: ComponentFixture<MaintenanceManagementComponent>;
  calls: {
    recordRequests: CreateMaintenanceRecordRequest[];
    scheduleRequests: CreateMaintenanceScheduleRequest[];
    completionRequests: { id: string; request: CompleteMaintenanceScheduleRequest }[];
  };
}> {
  const calls = {
    recordRequests: [] as CreateMaintenanceRecordRequest[],
    scheduleRequests: [] as CreateMaintenanceScheduleRequest[],
    completionRequests: [] as { id: string; request: CompleteMaintenanceScheduleRequest }[],
  };
  const maintenanceServiceStub = {
    listRecords: () => (sources.records ?? (() => of(recordPage())))(),
    listSchedules: () => (sources.schedules ?? (() => of(schedulePage())))(),
    createRecord: (request: CreateMaintenanceRecordRequest) => {
      calls.recordRequests.push(request);
      return of(recordResponse());
    },
    createSchedule: (request: CreateMaintenanceScheduleRequest) => {
      calls.scheduleRequests.push(request);
      return of(schedule());
    },
    completeSchedule: (id: string, request: CompleteMaintenanceScheduleRequest) => {
      calls.completionRequests.push({ id, request });
      return of(schedule());
    },
  };
  const vehicleServiceStub = {
    list: () => (sources.vehicles ?? (() => of(vehiclePage())))(),
  };

  await TestBed.configureTestingModule({
    imports: [MaintenanceManagementComponent],
    providers: [
      { provide: MaintenanceService, useValue: maintenanceServiceStub },
      { provide: VehicleService, useValue: vehicleServiceStub },
      { provide: AuthService, useValue: { isCompanyOwner: () => isCompanyOwner } },
    ],
  }).compileComponents();

  const fixture = TestBed.createComponent(MaintenanceManagementComponent);
  fixture.detectChanges();
  return { fixture, calls };
}

async function updateModel(
  fixture: ComponentFixture<MaintenanceManagementComponent>,
  selector: string,
  value: string | number,
): Promise<void> {
  const control = fixture.nativeElement.querySelector(selector) as
    | HTMLInputElement
    | HTMLSelectElement;
  control.value = String(value);
  control.dispatchEvent(
    new Event(control instanceof HTMLSelectElement ? 'change' : 'input', { bubbles: true }),
  );
  return fixture.whenStable().then(() => fixture.detectChanges());
}

function recordPage(): MaintenanceRecordPage {
  return {
    items: [recordResponse()],
    page: 1,
    pageSize: 20,
    totalCount: 1,
  };
}

function recordResponse() {
  return {
    id: 'rec-1',
    organizationId: 'org-1',
    vehicleId: 'veh-1',
    vehiclePlateNumber: 'AA-2-12345',
    type: MaintenanceType.Preventive,
    description: 'Oil change',
    performedOn: '2026-11-20',
    odometer: 12550,
    laborCost: 500,
    partsCost: 1500,
    totalCost: 2000,
    currencyCode: 'ETB',
    serviceProvider: 'Addis Auto',
    reference: null,
    notes: null,
  };
}

function schedulePage(): MaintenanceSchedulePage {
  return {
    items: [schedule()],
    page: 1,
    pageSize: 20,
    totalCount: 1,
  };
}

function schedule(): MaintenanceSchedule {
  return {
    id: 'schedule-1',
    organizationId: 'org-1',
    vehicleId: 'veh-1',
    vehiclePlateNumber: 'AA-2-12345',
    name: 'Oil service',
    description: null,
    nextDueDate: '2027-01-01',
    nextDueMileage: 12000,
    intervalDays: 180,
    intervalMileage: 10000,
    status: MaintenanceScheduleStatus.Active,
    isDue: true,
  };
}

function vehiclePage(): VehiclePage {
  return {
    items: [
      {
        id: 'veh-1',
        organizationId: 'org-1',
        plateNumber: 'AA-2-12345',
        make: 'Isuzu',
        model: 'NPR',
        year: 2021,
        type: 4,
        fuelType: 2,
        currentMileage: 12550,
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
