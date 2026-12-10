import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import {
  CompleteInspectionRequest,
  CreateInspectionRequest,
  DEFAULT_CHECKLIST_ITEMS,
  INSPECTION_RESULTS,
  Inspection,
  InspectionChecklistItemDefinition,
  InspectionPage,
  InspectionResult,
  InspectionStatus,
} from '../../core/inspections/inspection.models';
import { InspectionService } from '../../core/inspections/inspection.service';
import { Vehicle, VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';

interface InspectionForm {
  vehicleId: string;
  odometer: number;
  checklistVersion: string;
  notes: string;
}

interface ChecklistResponseDraft {
  key: string;
  label: string;
  isCritical: boolean;
  result: InspectionResult;
  notes: string;
}

type InspectionField = 'vehicleId' | 'odometer' | 'checklistVersion';
type InspectionFieldErrors = Partial<Record<InspectionField, string>>;

@Component({
  selector: 'app-inspection-management',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'inspection-management' },
  templateUrl: './inspection-management.component.html',
})
export class InspectionManagementComponent implements OnInit {
  private readonly inspectionService = inject(InspectionService);
  private readonly vehicleService = inject(VehicleService);

  protected readonly inspectionPage = signal<InspectionPage | null>(null);
  protected readonly vehiclePage = signal<VehiclePage | null>(null);
  protected readonly loading = signal(false);
  protected readonly vehiclesLoading = signal(false);
  protected readonly saving = signal(false);
  protected readonly completing = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly completeError = signal<string | null>(null);
  protected readonly fieldErrors = signal<InspectionFieldErrors>({});
  protected readonly noticeMessage = signal<string | null>(null);
  protected readonly formOpen = signal(false);
  protected readonly completingInspection = signal<Inspection | null>(null);
  protected readonly selectedVehicle = signal<Vehicle | null>(null);
  protected readonly filterVehicleId = signal('');
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);

  protected readonly results = INSPECTION_RESULTS;
  protected readonly InspectionStatus = InspectionStatus;

  protected readonly form: InspectionForm = {
    vehicleId: '',
    odometer: 0,
    checklistVersion: 'v1.0',
    notes: '',
  };

  protected checklistItems: InspectionChecklistItemDefinition[] = DEFAULT_CHECKLIST_ITEMS.map(
    (item) => ({ ...item }),
  );
  protected responseDrafts: ChecklistResponseDraft[] = [];

  protected readonly inspections = computed(() => this.inspectionPage()?.items ?? []);
  protected readonly totalPages = computed(() => {
    const p = this.inspectionPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  ngOnInit(): void {
    this.loadVehicles();
    this.loadInspections();
  }

  loadVehicles(): void {
    this.vehiclesLoading.set(true);
    this.vehicleService
      .list(1, 100, '')
      .pipe(finalize(() => this.vehiclesLoading.set(false)))
      .subscribe({
        next: (page) => this.vehiclePage.set(page),
        error: () => {
          // Vehicle filter is optional; keep table usable even if vehicle lookup fails.
        },
      });
  }

  loadInspections(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.inspectionService
      .list(this.page(), this.pageSize(), this.filterVehicleId() || null)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.inspectionPage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load inspections.'));
        },
      });
  }

  applyFilter(): void {
    this.page.set(1);
    this.loadInspections();
  }

  previousPage(): void {
    if (this.page() <= 1 || this.loading()) {
      return;
    }
    this.page.update((p) => p - 1);
    this.loadInspections();
  }

  nextPage(): void {
    if (this.page() >= this.totalPages() || this.loading()) {
      return;
    }
    this.page.update((p) => p + 1);
    this.loadInspections();
  }

  beginCreate(): void {
    this.formOpen.set(true);
    this.completingInspection.set(null);
    this.formError.set(null);
    this.fieldErrors.set({});
    this.noticeMessage.set(null);
    this.form.vehicleId = '';
    this.form.odometer = 0;
    this.form.checklistVersion = 'v1.0';
    this.form.notes = '';
    this.selectedVehicle.set(null);
    this.checklistItems = DEFAULT_CHECKLIST_ITEMS.map((item) => ({ ...item }));
    if (!this.vehiclePage()) {
      this.loadVehicles();
    }
  }

  closeForm(): void {
    this.formOpen.set(false);
    this.formError.set(null);
    this.fieldErrors.set({});
  }

  onVehicleSelected(vehicleId: string): void {
    this.form.vehicleId = vehicleId;
    this.clearFieldError('vehicleId');
    const found = this.vehiclePage()?.items.find((v) => v.id === vehicleId) ?? null;
    this.selectedVehicle.set(found);
    if (found) {
      this.form.odometer = found.currentMileage;
    }
  }

  clearFieldError(field: InspectionField): void {
    this.fieldErrors.update((current) => {
      const next = { ...current };
      delete next[field];
      return next;
    });
  }

  submitInspection(): void {
    const errors: InspectionFieldErrors = {};
    if (!this.form.vehicleId) {
      errors.vehicleId = 'Select a vehicle.';
    }
    if (!this.form.checklistVersion.trim()) {
      errors.checklistVersion = 'Checklist version is required.';
    }
    const minMileage = this.selectedVehicle()?.currentMileage ?? 0;
    if (this.form.odometer < minMileage || this.form.odometer < 0) {
      errors.odometer = `Odometer must be at least ${minMileage} km.`;
    }
    if (Object.keys(errors).length > 0) {
      this.fieldErrors.set(errors);
      return;
    }

    const request: CreateInspectionRequest = {
      vehicleId: this.form.vehicleId,
      odometer: Number(this.form.odometer),
      checklistVersion: this.form.checklistVersion.trim(),
      checklistItems: this.checklistItems,
      notes: this.form.notes.trim() || null,
    };

    this.saving.set(true);
    this.formError.set(null);
    this.inspectionService
      .create(request)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (created) => {
          this.formOpen.set(false);
          this.noticeMessage.set(`Started inspection for ${created.vehiclePlateNumber}.`);
          this.loadInspections();
        },
        error: (err: HttpErrorResponse) => {
          this.formError.set(getApiMessage(err, 'Unable to start inspection.'));
        },
      });
  }

  beginComplete(inspection: Inspection): void {
    this.formOpen.set(false);
    this.completeError.set(null);
    this.noticeMessage.set(null);
    this.completingInspection.set(inspection);
    this.responseDrafts = inspection.checklistItems.map((item) => ({
      key: item.key,
      label: item.label,
      isCritical: item.isCritical,
      result: InspectionResult.Pass,
      notes: '',
    }));
  }

  cancelComplete(): void {
    this.completingInspection.set(null);
    this.completeError.set(null);
  }

  submitCompletion(): void {
    const target = this.completingInspection();
    if (!target) {
      return;
    }

    const request: CompleteInspectionRequest = {
      responses: this.responseDrafts.map((draft) => ({
        key: draft.key,
        result: Number(draft.result) as InspectionResult,
        notes: draft.notes.trim() || null,
      })),
    };

    this.completing.set(true);
    this.completeError.set(null);
    this.inspectionService
      .complete(target.id, request)
      .pipe(finalize(() => this.completing.set(false)))
      .subscribe({
        next: (updated) => {
          this.completingInspection.set(null);
          const oosNote = updated.requiresVehicleOutOfService
            ? ' Critical failure recorded — vehicle flagged for out-of-service.'
            : '';
          this.noticeMessage.set(
            `Completed inspection for ${updated.vehiclePlateNumber} (${this.statusLabel(updated.status)}).${oosNote}`,
          );
          this.loadInspections();
        },
        error: (err: HttpErrorResponse) => {
          this.completeError.set(getApiMessage(err, 'Unable to complete inspection.'));
        },
      });
  }

  statusLabel(status: InspectionStatus): string {
    switch (status) {
      case InspectionStatus.InProgress:
        return 'In progress';
      case InspectionStatus.Passed:
        return 'Passed';
      case InspectionStatus.Failed:
        return 'Failed';
      default:
        return 'Unknown';
    }
  }

  formatDate(value: string | null): string {
    if (!value) {
      return '—';
    }
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
  }
}
