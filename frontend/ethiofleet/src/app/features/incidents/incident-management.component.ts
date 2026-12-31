import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import { DriverPage } from '../../core/drivers/driver.models';
import { DriverService } from '../../core/drivers/driver.service';
import {
  CreateIncidentRequest,
  INCIDENT_SEVERITIES,
  INCIDENT_STATUSES,
  INCIDENT_TYPES,
  Incident,
  IncidentPage,
  IncidentSeverity,
  IncidentStatus,
  IncidentType,
  UpdateIncidentStatusRequest,
} from '../../core/incidents/incident.models';
import { IncidentService } from '../../core/incidents/incident.service';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';

interface IncidentForm {
  vehicleId: string;
  driverId: string;
  type: IncidentType;
  severity: IncidentSeverity;
  occurredAt: string;
  location: string;
  description: string;
  estimatedCost: number | null;
  currencyCode: string;
}

interface IncidentStatusForm {
  status: IncidentStatus;
  resolutionNotes: string;
  actualCost: number | null;
}

type IncidentField = 'vehicleId' | 'location' | 'description';
type IncidentFieldErrors = Partial<Record<IncidentField, string>>;

@Component({
  selector: 'app-incident-management',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'incident-management' },
  templateUrl: './incident-management.component.html',
})
export class IncidentManagementComponent implements OnInit {
  private readonly incidentService = inject(IncidentService);
  private readonly vehicleService = inject(VehicleService);
  private readonly driverService = inject(DriverService);
  private readonly auth = inject(AuthService);

  protected readonly incidentPage = signal<IncidentPage | null>(null);
  protected readonly vehiclePage = signal<VehiclePage | null>(null);
  protected readonly driverPage = signal<DriverPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly updatingStatus = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly statusError = signal<string | null>(null);
  protected readonly fieldErrors = signal<IncidentFieldErrors>({});
  protected readonly noticeMessage = signal<string | null>(null);
  protected readonly formOpen = signal(false);
  protected readonly editingIncident = signal<Incident | null>(null);
  protected readonly filterVehicleId = signal('');
  protected readonly filterStatus = signal<IncidentStatus | ''>('');
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);

  protected readonly incidentTypes = INCIDENT_TYPES;
  protected readonly incidentSeverities = INCIDENT_SEVERITIES;
  protected readonly incidentStatuses = INCIDENT_STATUSES;
  protected readonly IncidentStatus = IncidentStatus;

  protected readonly form: IncidentForm = {
    vehicleId: '',
    driverId: '',
    type: IncidentType.Accident,
    severity: IncidentSeverity.Medium,
    occurredAt: localDateTimeValue(),
    location: '',
    description: '',
    estimatedCost: null,
    currencyCode: 'ETB',
  };

  protected readonly statusForm: IncidentStatusForm = {
    status: IncidentStatus.UnderInvestigation,
    resolutionNotes: '',
    actualCost: null,
  };

  protected readonly isCompanyOwner = computed(() => this.auth.isCompanyOwner());
  protected readonly incidents = computed(() => this.incidentPage()?.items ?? []);
  protected readonly totalPages = computed(() => {
    const p = this.incidentPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  ngOnInit(): void {
    this.loadVehiclesAndDrivers();
    this.loadIncidents();
  }

  loadVehiclesAndDrivers(): void {
    this.vehicleService.list(1, 100, '').subscribe({
      next: (page) => this.vehiclePage.set(page),
      error: () => {},
    });
    this.driverService.list(1, 100, '').subscribe({
      next: (page) => this.driverPage.set(page),
      error: () => {},
    });
  }

  loadIncidents(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    const statusValue = this.filterStatus() === '' ? null : Number(this.filterStatus());
    this.incidentService
      .list(this.page(), this.pageSize(), this.filterVehicleId() || null, statusValue)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.incidentPage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load incidents.'));
        },
      });
  }

  applyFilter(): void {
    this.page.set(1);
    this.loadIncidents();
  }

  previousPage(): void {
    if (this.page() <= 1 || this.loading()) {
      return;
    }
    this.page.update((p) => p - 1);
    this.loadIncidents();
  }

  nextPage(): void {
    if (this.page() >= this.totalPages() || this.loading()) {
      return;
    }
    this.page.update((p) => p + 1);
    this.loadIncidents();
  }

  beginCreate(): void {
    this.formOpen.set(true);
    this.editingIncident.set(null);
    this.formError.set(null);
    this.fieldErrors.set({});
    this.noticeMessage.set(null);
    this.form.vehicleId = '';
    this.form.driverId = '';
    this.form.type = IncidentType.Accident;
    this.form.severity = IncidentSeverity.Medium;
    this.form.occurredAt = localDateTimeValue();
    this.form.location = '';
    this.form.description = '';
    this.form.estimatedCost = null;
    this.form.currencyCode = 'ETB';
  }

  closeForm(): void {
    this.formOpen.set(false);
    this.formError.set(null);
    this.fieldErrors.set({});
  }

  clearFieldError(field: IncidentField): void {
    this.fieldErrors.update((current) => {
      const next = { ...current };
      delete next[field];
      return next;
    });
  }

  submitIncident(): void {
    const errors: IncidentFieldErrors = {};
    if (!this.form.vehicleId) {
      errors.vehicleId = 'Select a vehicle.';
    }
    if (!this.form.location.trim()) {
      errors.location = 'Location is required.';
    }
    if (!this.form.description.trim()) {
      errors.description = 'Description is required.';
    }
    if (Object.keys(errors).length > 0) {
      this.fieldErrors.set(errors);
      return;
    }

    const request: CreateIncidentRequest = {
      vehicleId: this.form.vehicleId,
      driverId: this.form.driverId || null,
      type: Number(this.form.type) as IncidentType,
      severity: Number(this.form.severity) as IncidentSeverity,
      occurredAt: new Date(this.form.occurredAt).toISOString(),
      location: this.form.location.trim(),
      description: this.form.description.trim(),
      estimatedCost:
        this.form.estimatedCost !== null && this.form.estimatedCost !== undefined
          ? Number(this.form.estimatedCost)
          : null,
      currencyCode: this.form.currencyCode.trim() || 'ETB',
    };

    this.saving.set(true);
    this.formError.set(null);
    this.incidentService
      .create(request)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (created) => {
          this.formOpen.set(false);
          this.noticeMessage.set(`Reported incident for ${created.vehiclePlateNumber}.`);
          this.loadIncidents();
        },
        error: (err: HttpErrorResponse) => {
          this.formError.set(getApiMessage(err, 'Unable to report incident.'));
        },
      });
  }

  beginStatusUpdate(incident: Incident): void {
    this.formOpen.set(false);
    this.statusError.set(null);
    this.noticeMessage.set(null);
    this.editingIncident.set(incident);
    this.statusForm.status =
      incident.status === IncidentStatus.Open
        ? IncidentStatus.UnderInvestigation
        : IncidentStatus.Resolved;
    this.statusForm.resolutionNotes = incident.resolutionNotes ?? '';
    this.statusForm.actualCost = incident.actualCost ?? incident.estimatedCost;
  }

  cancelStatusUpdate(): void {
    this.editingIncident.set(null);
    this.statusError.set(null);
  }

  submitStatusUpdate(): void {
    const target = this.editingIncident();
    if (!target) {
      return;
    }

    const nextStatus = Number(this.statusForm.status) as IncidentStatus;
    if (
      (nextStatus === IncidentStatus.Resolved || nextStatus === IncidentStatus.Closed) &&
      !this.statusForm.resolutionNotes.trim()
    ) {
      this.statusError.set('Resolution notes are required to resolve or close an incident.');
      return;
    }

    const request: UpdateIncidentStatusRequest = {
      status: nextStatus,
      resolutionNotes: this.statusForm.resolutionNotes.trim() || null,
      actualCost:
        this.statusForm.actualCost !== null && this.statusForm.actualCost !== undefined
          ? Number(this.statusForm.actualCost)
          : null,
    };

    this.updatingStatus.set(true);
    this.statusError.set(null);
    this.incidentService
      .updateStatus(target.id, request)
      .pipe(finalize(() => this.updatingStatus.set(false)))
      .subscribe({
        next: (updated) => {
          this.editingIncident.set(null);
          this.noticeMessage.set(
            `Updated incident for ${updated.vehiclePlateNumber} to ${this.statusLabel(updated.status)}.`,
          );
          this.loadIncidents();
        },
        error: (err: HttpErrorResponse) => {
          this.statusError.set(getApiMessage(err, 'Unable to update incident status.'));
        },
      });
  }

  typeLabel(type: IncidentType): string {
    return this.incidentTypes.find((t) => t.value === type)?.label ?? 'Other';
  }

  severityLabel(severity: IncidentSeverity): string {
    return this.incidentSeverities.find((s) => s.value === severity)?.label ?? 'Unknown';
  }

  statusLabel(status: IncidentStatus): string {
    return this.incidentStatuses.find((s) => s.value === status)?.label ?? 'Unknown';
  }

  formatDate(value: string): string {
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
  }
}

function localDateTimeValue(): string {
  const now = new Date();
  const offset = now.getTimezoneOffset() * 60000;
  return new Date(now.getTime() - offset).toISOString().slice(0, 16);
}
