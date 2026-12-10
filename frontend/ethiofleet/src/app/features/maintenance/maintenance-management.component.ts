import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import {
  CompleteMaintenanceScheduleRequest,
  CreateMaintenanceRecordRequest,
  CreateMaintenanceScheduleRequest,
  MAINTENANCE_TYPES,
  MaintenanceRecordPage,
  MaintenanceSchedule,
  MaintenanceSchedulePage,
  MaintenanceScheduleStatus,
  MaintenanceType,
} from '../../core/maintenance/maintenance.models';
import { MaintenanceService } from '../../core/maintenance/maintenance.service';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';

interface MaintenanceRecordForm {
  vehicleId: string;
  type: MaintenanceType;
  description: string;
  performedOn: string;
  odometer: number;
  laborCost: number;
  partsCost: number;
  serviceProvider: string;
  reference: string;
  notes: string;
}

interface MaintenanceScheduleForm {
  vehicleId: string;
  name: string;
  description: string;
  nextDueDate: string;
  nextDueMileage: number | null;
  intervalDays: number | null;
  intervalMileage: number | null;
}

type RecordField = 'vehicleId' | 'description' | 'odometer';
type ScheduleField = 'vehicleId' | 'name';
type CompletionField = 'completedOn' | 'completedAtMileage';

@Component({
  selector: 'app-maintenance-management',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'maintenance-management' },
  templateUrl: './maintenance-management.component.html',
})
export class MaintenanceManagementComponent implements OnInit {
  private readonly maintenanceService = inject(MaintenanceService);
  private readonly vehicleService = inject(VehicleService);
  private readonly auth = inject(AuthService);

  protected readonly activeTab = signal<'records' | 'schedules'>('records');
  protected readonly recordsPage = signal<MaintenanceRecordPage | null>(null);
  protected readonly schedulesPage = signal<MaintenanceSchedulePage | null>(null);
  protected readonly vehiclePage = signal<VehiclePage | null>(null);
  protected readonly vehiclesLoading = signal(false);
  protected readonly recordsLoading = signal(false);
  protected readonly schedulesLoading = signal(false);
  protected readonly loading = computed(
    () => this.vehiclesLoading() || this.recordsLoading() || this.schedulesLoading(),
  );
  protected readonly saving = signal(false);
  protected readonly vehicleErrorMessage = signal<string | null>(null);
  protected readonly recordsErrorMessage = signal<string | null>(null);
  protected readonly schedulesErrorMessage = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly recordFieldErrors = signal<Partial<Record<RecordField, string>>>({});
  protected readonly scheduleFieldErrors = signal<Partial<Record<ScheduleField, string>>>({});
  protected readonly completionFieldErrors = signal<Partial<Record<CompletionField, string>>>({});
  protected readonly scheduleTriggerError = signal<string | null>(null);
  protected readonly noticeMessage = signal<string | null>(null);
  protected readonly vehiclesStatusMessage = signal('');
  protected readonly recordsStatusMessage = signal('');
  protected readonly schedulesStatusMessage = signal('');
  protected readonly recordFormOpen = signal(false);
  protected readonly scheduleFormOpen = signal(false);
  protected readonly completingSchedule = signal<MaintenanceSchedule | null>(null);
  protected readonly filterVehicleId = signal('');
  protected readonly dueOnly = signal(false);
  protected readonly recordsPageNumber = signal(1);
  protected readonly schedulesPageNumber = signal(1);
  protected readonly pageSize = signal(20);

  protected readonly maintenanceTypes = MAINTENANCE_TYPES;

  protected readonly recordForm: MaintenanceRecordForm = {
    vehicleId: '',
    type: MaintenanceType.Preventive,
    description: '',
    performedOn: todayIsoDate(),
    odometer: 0,
    laborCost: 0,
    partsCost: 0,
    serviceProvider: '',
    reference: '',
    notes: '',
  };

  protected readonly scheduleForm: MaintenanceScheduleForm = {
    vehicleId: '',
    name: '',
    description: '',
    nextDueDate: '',
    nextDueMileage: null,
    intervalDays: null,
    intervalMileage: null,
  };

  protected completeForm: CompleteMaintenanceScheduleRequest = {
    completedOn: todayIsoDate(),
    completedAtMileage: 0,
  };

  private formOpener: HTMLButtonElement | null = null;
  private pendingFocus: 'record' | 'schedule' | 'completion' | null = null;

  @ViewChild('recordFormHeading')
  private set recordFormHeading(element: ElementRef<HTMLElement> | undefined) {
    this.focusHeading('record', element);
  }

  @ViewChild('scheduleFormHeading')
  private set scheduleFormHeading(element: ElementRef<HTMLElement> | undefined) {
    this.focusHeading('schedule', element);
  }

  @ViewChild('completeScheduleHeading')
  private set completeScheduleHeading(element: ElementRef<HTMLElement> | undefined) {
    this.focusHeading('completion', element);
  }

  protected readonly isCompanyOwner = computed(() => this.auth.isCompanyOwner());
  protected readonly records = computed(() => this.recordsPage()?.items ?? []);
  protected readonly schedules = computed(() => this.schedulesPage()?.items ?? []);
  protected selectedRecordVehicle() {
    return this.vehiclePage()?.items.find((vehicle) => vehicle.id === this.recordForm.vehicleId) ?? null;
  }
  protected readonly completingVehicle = computed(() => {
    const schedule = this.completingSchedule();
    return schedule
      ? this.vehiclePage()?.items.find((vehicle) => vehicle.id === schedule.vehicleId) ?? null
      : null;
  });
  protected readonly completionMinimumMileage = computed(
    () => this.completingVehicle()?.currentMileage ?? 0,
  );
  protected readonly totalRecordPages = computed(() => {
    const p = this.recordsPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });
  protected readonly totalSchedulePages = computed(() => {
    const p = this.schedulesPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });
  protected readonly pageTotalCost = computed(() =>
    this.records().reduce((sum, r) => sum + (Number(r.totalCost) || 0), 0),
  );

  ngOnInit(): void {
    this.loadVehicles();
    this.loadRecords();
    this.loadSchedules();
  }

  switchTab(tab: 'records' | 'schedules'): void {
    this.activeTab.set(tab);
    this.formError.set(null);
  }

  loadVehicles(): void {
    this.vehiclesLoading.set(true);
    this.vehicleErrorMessage.set(null);
    this.vehiclesStatusMessage.set('Loading vehicles.');
    this.vehicleService
      .list(1, 50, '')
      .pipe(finalize(() => this.vehiclesLoading.set(false)))
      .subscribe({
        next: (page) => {
          this.vehiclePage.set(page);
          this.vehiclesStatusMessage.set(
            page.totalCount > 0 ? `${page.totalCount} vehicles loaded.` : 'No vehicles are available.',
          );
        },
        error: (error: HttpErrorResponse) => {
          const message = getApiMessage(error, 'Failed to load vehicles.');
          this.vehicleErrorMessage.set(message);
          this.vehiclesStatusMessage.set(`Failed to load vehicles. ${message}`);
        },
      });
  }

  loadRecords(): void {
    this.recordsLoading.set(true);
    this.recordsErrorMessage.set(null);
    this.recordsStatusMessage.set('Loading maintenance records.');
    this.maintenanceService
      .listRecords(this.recordsPageNumber(), this.pageSize(), this.filterVehicleId() || null)
      .pipe(finalize(() => this.recordsLoading.set(false)))
      .subscribe({
        next: (page) => {
          this.recordsPage.set(page);
          this.recordsStatusMessage.set(
            page.totalCount > 0
              ? `${page.totalCount} maintenance records loaded.`
              : 'No maintenance records found.',
          );
        },
        error: (error: HttpErrorResponse) => {
          const message = getApiMessage(error, 'Failed to load maintenance records.');
          this.recordsErrorMessage.set(message);
          this.recordsStatusMessage.set(`Failed to load maintenance records. ${message}`);
        },
      });
  }

  loadSchedules(): void {
    this.schedulesLoading.set(true);
    this.schedulesErrorMessage.set(null);
    this.schedulesStatusMessage.set('Loading maintenance schedules.');
    this.maintenanceService
      .listSchedules(
        this.schedulesPageNumber(),
        this.pageSize(),
        this.filterVehicleId() || null,
        this.dueOnly(),
      )
      .pipe(finalize(() => this.schedulesLoading.set(false)))
      .subscribe({
        next: (page) => {
          this.schedulesPage.set(page);
          this.schedulesStatusMessage.set(
            page.totalCount > 0
              ? `${page.totalCount} maintenance schedules loaded.`
              : 'No maintenance schedules found.',
          );
        },
        error: (error: HttpErrorResponse) => {
          const message = getApiMessage(error, 'Failed to load maintenance schedules.');
          this.schedulesErrorMessage.set(message);
          this.schedulesStatusMessage.set(`Failed to load maintenance schedules. ${message}`);
        },
      });
  }

  onVehicleFilterChange(vehicleId: string): void {
    this.filterVehicleId.set(vehicleId);
    this.recordsPageNumber.set(1);
    this.schedulesPageNumber.set(1);
    this.loadRecords();
    this.loadSchedules();
  }

  toggleDueOnly(checked: boolean): void {
    this.dueOnly.set(checked);
    this.schedulesPageNumber.set(1);
    this.loadSchedules();
  }

  beginCreateRecord(event: MouseEvent): void {
    if (!this.isCompanyOwner()) {
      return;
    }
    this.rememberFormOpener(event);
    this.pendingFocus = 'record';
    this.recordFormOpen.set(true);
    this.scheduleFormOpen.set(false);
    this.completingSchedule.set(null);
    this.formError.set(null);
    this.recordFieldErrors.set({});
    this.scheduleFieldErrors.set({});
    this.completionFieldErrors.set({});
    this.scheduleTriggerError.set(null);
    this.noticeMessage.set(null);
    this.recordForm.vehicleId = '';
    this.recordForm.type = MaintenanceType.Preventive;
    this.recordForm.description = '';
    this.recordForm.performedOn = todayIsoDate();
    this.recordForm.odometer = 0;
    this.recordForm.laborCost = 0;
    this.recordForm.partsCost = 0;
    this.recordForm.serviceProvider = '';
    this.recordForm.reference = '';
    this.recordForm.notes = '';
  }

  beginCreateSchedule(event: MouseEvent): void {
    if (!this.isCompanyOwner()) {
      return;
    }
    this.rememberFormOpener(event);
    this.pendingFocus = 'schedule';
    this.scheduleFormOpen.set(true);
    this.recordFormOpen.set(false);
    this.completingSchedule.set(null);
    this.formError.set(null);
    this.recordFieldErrors.set({});
    this.scheduleFieldErrors.set({});
    this.completionFieldErrors.set({});
    this.scheduleTriggerError.set(null);
    this.noticeMessage.set(null);
    this.scheduleForm.vehicleId = '';
    this.scheduleForm.name = '';
    this.scheduleForm.description = '';
    this.scheduleForm.nextDueDate = '';
    this.scheduleForm.nextDueMileage = null;
    this.scheduleForm.intervalDays = null;
    this.scheduleForm.intervalMileage = null;
  }

  onRecordVehicleSelected(vehicleId: string): void {
    this.recordForm.vehicleId = vehicleId;
    this.clearRecordFieldError('vehicleId');
    this.recordForm.odometer =
      this.vehiclePage()?.items.find((vehicle) => vehicle.id === vehicleId)?.currentMileage ?? 0;
  }

  clearRecordFieldError(field: RecordField): void {
    this.recordFieldErrors.update((errors) => removeFieldError(errors, field));
  }

  clearScheduleFieldError(field: ScheduleField): void {
    this.scheduleFieldErrors.update((errors) => removeFieldError(errors, field));
  }

  clearCompletionFieldError(field: CompletionField): void {
    this.completionFieldErrors.update((errors) => removeFieldError(errors, field));
  }

  clearScheduleTriggerError(): void {
    this.scheduleTriggerError.set(null);
  }

  closeForms(): void {
    this.recordFormOpen.set(false);
    this.scheduleFormOpen.set(false);
    this.completingSchedule.set(null);
    this.formError.set(null);
    this.recordFieldErrors.set({});
    this.scheduleFieldErrors.set({});
    this.completionFieldErrors.set({});
    this.scheduleTriggerError.set(null);
    this.restoreFormFocus();
  }

  submitRecord(): void {
    this.formError.set(null);
    this.recordFieldErrors.set({});
    const errors: Partial<Record<RecordField, string>> = {};
    if (!this.recordForm.vehicleId) {
      errors.vehicleId = 'Select a vehicle.';
    }
    if (!this.recordForm.description.trim()) {
      errors.description = 'Enter a maintenance description.';
    }
    if (Object.keys(errors).length > 0) {
      this.recordFieldErrors.set(errors);
      return;
    }

    const vehicle = this.selectedRecordVehicle();
    if (!vehicle) {
      this.recordFieldErrors.set({ vehicleId: 'Select a vehicle available to this organization.' });
      return;
    }
    if (this.recordForm.odometer < vehicle.currentMileage) {
      this.recordFieldErrors.set({
        odometer: `Odometer cannot be less than the vehicle's current mileage (${vehicle.currentMileage} km).`,
      });
      return;
    }

    const payload: CreateMaintenanceRecordRequest = {
      vehicleId: this.recordForm.vehicleId,
      type: Number(this.recordForm.type) as MaintenanceType,
      description: this.recordForm.description.trim(),
      performedOn: this.recordForm.performedOn,
      odometer: Number(this.recordForm.odometer),
      laborCost: Number(this.recordForm.laborCost),
      partsCost: Number(this.recordForm.partsCost),
      currencyCode: 'ETB',
      serviceProvider: this.recordForm.serviceProvider.trim() || null,
      reference: this.recordForm.reference.trim() || null,
      notes: this.recordForm.notes.trim() || null,
    };

    this.saving.set(true);
    this.formError.set(null);
    this.maintenanceService
      .createRecord(payload)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.recordFormOpen.set(false);
          this.noticeMessage.set('Maintenance record logged.');
          this.restoreFormFocus();
          this.loadRecords();
        },
        error: (error: HttpErrorResponse) =>
          this.formError.set(getApiMessage(error, 'Failed to log maintenance record.')),
      });
  }

  submitSchedule(): void {
    this.formError.set(null);
    this.scheduleFieldErrors.set({});
    const errors: Partial<Record<ScheduleField, string>> = {};
    if (!this.scheduleForm.vehicleId) {
      errors.vehicleId = 'Select a vehicle.';
    }
    if (!this.scheduleForm.name.trim()) {
      errors.name = 'Enter a schedule name.';
    }
    if (Object.keys(errors).length > 0) {
      this.scheduleFieldErrors.set(errors);
      return;
    }
    if (!this.scheduleForm.nextDueDate && this.scheduleForm.nextDueMileage === null) {
      this.scheduleTriggerError.set('Enter a next due date or a next due mileage. Intervals can be added to repeat the schedule.');
      return;
    }
    this.scheduleTriggerError.set(null);

    const payload: CreateMaintenanceScheduleRequest = {
      vehicleId: this.scheduleForm.vehicleId,
      name: this.scheduleForm.name.trim(),
      description: this.scheduleForm.description.trim() || null,
      nextDueDate: this.scheduleForm.nextDueDate || null,
      nextDueMileage: this.scheduleForm.nextDueMileage !== null ? Number(this.scheduleForm.nextDueMileage) : null,
      intervalDays: this.scheduleForm.intervalDays !== null ? Number(this.scheduleForm.intervalDays) : null,
      intervalMileage: this.scheduleForm.intervalMileage !== null ? Number(this.scheduleForm.intervalMileage) : null,
    };

    this.saving.set(true);
    this.formError.set(null);
    this.maintenanceService
      .createSchedule(payload)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.scheduleFormOpen.set(false);
          this.noticeMessage.set('Maintenance schedule created.');
          this.restoreFormFocus();
          this.loadSchedules();
        },
        error: (error: HttpErrorResponse) =>
          this.formError.set(getApiMessage(error, 'Failed to create maintenance schedule.')),
      });
  }

  beginCompleteSchedule(schedule: MaintenanceSchedule, event: MouseEvent): void {
    if (!this.isCompanyOwner()) {
      return;
    }
    this.rememberFormOpener(event);
    this.pendingFocus = 'completion';
    this.recordFormOpen.set(false);
    this.scheduleFormOpen.set(false);
    this.completingSchedule.set(schedule);
    this.completeForm = {
      completedOn: todayIsoDate(),
      completedAtMileage: Math.max(
        schedule.nextDueMileage ?? 0,
        this.vehiclePage()?.items.find((vehicle) => vehicle.id === schedule.vehicleId)?.currentMileage ?? 0,
      ),
    };
    this.formError.set(null);
    this.completionFieldErrors.set({});
    this.noticeMessage.set(null);
  }

  submitCompleteSchedule(): void {
    const schedule = this.completingSchedule();
    if (!schedule) {
      return;
    }
    this.formError.set(null);
    this.completionFieldErrors.set({});
    if (!this.completeForm.completedOn) {
      this.completionFieldErrors.set({ completedOn: 'Enter the completion date.' });
      return;
    }
    if (this.completeForm.completedAtMileage < this.completionMinimumMileage()) {
      this.completionFieldErrors.set({
        completedAtMileage: `Completion mileage cannot be less than the vehicle's current mileage (${this.completionMinimumMileage()} km).`,
      });
      return;
    }

    this.saving.set(true);
    this.formError.set(null);
    this.maintenanceService
      .completeSchedule(schedule.id, {
        completedOn: this.completeForm.completedOn,
        completedAtMileage: Number(this.completeForm.completedAtMileage),
      })
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.completingSchedule.set(null);
          this.noticeMessage.set(`Completed schedule "${schedule.name}".`);
          this.restoreFormFocus();
          this.loadSchedules();
        },
        error: (error: HttpErrorResponse) =>
          this.formError.set(getApiMessage(error, 'Failed to complete maintenance schedule.')),
      });
  }

  maintenanceTypeLabel(type: MaintenanceType): string {
    return this.maintenanceTypes.find((t) => t.value === type)?.label ?? 'Other';
  }

  scheduleStatusLabel(status: MaintenanceScheduleStatus): string {
    switch (status) {
      case MaintenanceScheduleStatus.Active:
        return 'Active';
      case MaintenanceScheduleStatus.Paused:
        return 'Paused';
      case MaintenanceScheduleStatus.Completed:
        return 'Completed';
      default:
        return 'Unknown';
    }
  }

  private rememberFormOpener(event: MouseEvent): void {
    this.formOpener = event.currentTarget instanceof HTMLButtonElement ? event.currentTarget : null;
  }

  private focusHeading(
    target: 'record' | 'schedule' | 'completion',
    heading: ElementRef<HTMLElement> | undefined,
  ): void {
    if (heading && this.pendingFocus === target) {
      this.pendingFocus = null;
      heading.nativeElement.focus();
    }
  }

  private restoreFormFocus(): void {
    this.pendingFocus = null;
    const opener = this.formOpener;
    this.formOpener = null;
    if (opener?.isConnected) {
      opener.focus();
    }
  }
}

function todayIsoDate(): string {
  const today = new Date();
  const year = today.getFullYear();
  const month = String(today.getMonth() + 1).padStart(2, '0');
  const day = String(today.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

function removeFieldError<T extends string>(
  errors: Partial<Record<T, string>>,
  field: T,
): Partial<Record<T, string>> {
  if (!errors[field]) {
    return errors;
  }

  const next = { ...errors };
  delete next[field];
  return next;
}
