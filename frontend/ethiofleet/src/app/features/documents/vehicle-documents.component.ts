import { HttpErrorResponse } from '@angular/common/http';
import { Component, ElementRef, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import { VehicleDocumentService } from '../../core/documents/vehicle-document.service';
import {
  UploadVehicleDocumentRequest,
  VehicleDocument,
  VehicleDocumentPage,
  VehicleDocumentStatus,
  VehicleDocumentType,
} from '../../core/documents/vehicle-document.models';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';

interface DocumentForm {
  type: VehicleDocumentType;
  name: string;
  issuedOn: string;
  expiresOn: string;
}

@Component({
  selector: 'app-vehicle-documents',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'vehicle-documents' },
  templateUrl: './vehicle-documents.component.html',
  styleUrl: './vehicle-documents.component.scss',
})
export class VehicleDocumentsComponent implements OnInit {
  private readonly documentService = inject(VehicleDocumentService);
  private readonly vehicleService = inject(VehicleService);
  private readonly auth = inject(AuthService);

  protected readonly vehiclePage = signal<VehiclePage | null>(null);
  protected readonly documentPage = signal<VehicleDocumentPage | null>(null);
  protected readonly selectedVehicleId = signal('');
  protected readonly vehicleSearchText = signal('');
  protected readonly vehicleLoading = signal(false);
  protected readonly documentsLoading = signal(false);
  protected readonly saving = signal(false);
  protected readonly downloadingId = signal<string | null>(null);
  protected readonly archivingId = signal<string | null>(null);
  protected readonly formOpen = signal(false);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly vehicleError = signal<string | null>(null);
  protected readonly documentsError = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly dateError = signal<string | null>(null);
  protected readonly noticeMessage = signal<string | null>(null);
  protected readonly vehicleStatus = signal('');
  protected readonly documentsStatus = signal('');
  protected readonly pageNumber = signal(1);
  protected readonly pageSize = 20;
  protected readonly maxFileSizeBytes = 50 * 1024 * 1024;
  protected readonly archivedStatus = VehicleDocumentStatus.Archived;
  protected readonly documentTypes = [
    { value: VehicleDocumentType.Insurance, label: 'Insurance' },
    { value: VehicleDocumentType.Registration, label: 'Registration' },
    { value: VehicleDocumentType.InspectionCertificate, label: 'Inspection certificate' },
    { value: VehicleDocumentType.Permit, label: 'Permit' },
    { value: VehicleDocumentType.Other, label: 'Other' },
  ];

  protected readonly form: DocumentForm = {
    type: VehicleDocumentType.Insurance,
    name: '',
    issuedOn: '',
    expiresOn: '',
  };
  protected readonly isCompanyOwner = computed(
    () => this.auth.currentSession()?.user.roles.includes('CompanyOwner') ?? false,
  );
  protected readonly documents = computed(() => this.documentPage()?.items ?? []);
  protected readonly selectedVehicle = computed(
    () => this.vehiclePage()?.items.find((vehicle) => vehicle.id === this.selectedVehicleId()) ?? null,
  );
  protected readonly totalPages = computed(() =>
    Math.max(1, Math.ceil((this.documentPage()?.totalCount ?? 0) / this.pageSize)),
  );

  private formOpener: HTMLButtonElement | null = null;
  private pendingHeadingFocus = false;
  private documentRequestId = 0;

  @ViewChild('uploadHeading')
  private set uploadHeading(element: ElementRef<HTMLElement> | undefined) {
    if (element && this.pendingHeadingFocus) {
      this.pendingHeadingFocus = false;
      element.nativeElement.focus();
    }
  }

  @ViewChild('documentsHeading')
  private documentsHeading?: ElementRef<HTMLElement>;

  constructor(private readonly host: ElementRef<HTMLElement>) {}

  ngOnInit(): void {
    this.loadVehicles();
  }

  protected loadVehicles(): void {
    this.vehicleLoading.set(true);
    this.vehicleError.set(null);
    this.vehicleStatus.set('Loading vehicles.');
    this.vehicleService
      .list(1, 50, this.vehicleSearchText().trim())
      .pipe(finalize(() => this.vehicleLoading.set(false)))
      .subscribe({
        next: (page) => {
          this.vehiclePage.set(page);
          this.vehicleStatus.set(
            page.totalCount > 0 ? `${page.totalCount} vehicles found.` : 'No vehicles found.',
          );
          if (!page.items.some((vehicle) => vehicle.id === this.selectedVehicleId())) {
            this.selectedVehicleId.set('');
            this.documentPage.set(null);
          }
        },
        error: (error: HttpErrorResponse) => {
          this.vehicleError.set(getApiMessage(error, 'Could not load vehicles.'));
          this.vehicleStatus.set('Vehicle search failed.');
        },
      });
  }

  protected selectVehicle(vehicleId: string): void {
    this.selectedVehicleId.set(vehicleId);
    this.pageNumber.set(1);
    this.documentPage.set(null);
    this.documentsError.set(null);
    this.noticeMessage.set(null);
    this.documentRequestId += 1;
    this.documentsLoading.set(false);
    if (vehicleId) {
      this.loadDocuments();
    }
  }

  protected loadDocuments(page = this.pageNumber()): void {
    const vehicleId = this.selectedVehicleId();
    if (!vehicleId) {
      return;
    }

    const requestId = ++this.documentRequestId;
    this.documentsLoading.set(true);
    this.documentsError.set(null);
    this.documentsStatus.set('Loading vehicle documents.');
    this.documentService
      .list(vehicleId, page, this.pageSize)
      .pipe(finalize(() => {
        if (requestId === this.documentRequestId) {
          this.documentsLoading.set(false);
        }
      }))
      .subscribe({
        next: (result) => {
          if (requestId !== this.documentRequestId) {
            return;
          }
          this.documentPage.set(result);
          this.pageNumber.set(result.page);
          this.documentsStatus.set(
            result.totalCount > 0
              ? `${result.totalCount} documents loaded.`
              : 'No documents found for this vehicle.',
          );
        },
        error: (error: HttpErrorResponse) => {
          if (requestId === this.documentRequestId) {
            this.documentsError.set(getApiMessage(error, 'Could not load vehicle documents.'));
            this.documentsStatus.set('Vehicle document loading failed.');
          }
        },
      });
  }

  protected goToPage(page: number): void {
    if (this.documentsLoading() || page < 1 || page > this.totalPages() || page === this.pageNumber()) {
      return;
    }
    this.pageNumber.set(page);
    this.loadDocuments(page);
  }

  protected beginUpload(event: MouseEvent): void {
    if (!this.isCompanyOwner() || !this.selectedVehicleId()) {
      return;
    }
    this.formOpener = event.currentTarget instanceof HTMLButtonElement ? event.currentTarget : null;
    this.form.type = VehicleDocumentType.Insurance;
    this.form.name = '';
    this.form.issuedOn = '';
    this.form.expiresOn = '';
    this.selectedFile.set(null);
    this.formError.set(null);
    this.dateError.set(null);
    this.actionError.set(null);
    this.noticeMessage.set(null);
    this.formOpen.set(true);
    this.pendingHeadingFocus = true;
  }

  protected closeForm(): void {
    this.formOpen.set(false);
    this.formError.set(null);
    this.dateError.set(null);
    this.selectedFile.set(null);
    this.formOpener?.focus();
    this.formOpener = null;
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    this.formError.set(
      file && file.size > this.maxFileSizeBytes
        ? 'Choose a file 50 MB or smaller.'
        : null,
    );
    this.selectedFile.set(file && file.size <= this.maxFileSizeBytes ? file : null);
    if (!this.selectedFile()) {
      input.value = '';
    }
  }

  protected submitUpload(): void {
    if (!this.isCompanyOwner()) {
      return;
    }
    this.formError.set(null);
    this.dateError.set(null);
    const file = this.selectedFile();
    if (!this.selectedVehicleId()) {
      this.formError.set('Select a vehicle before uploading a document.');
      return;
    }
    if (!this.form.name.trim()) {
      this.formError.set('Enter a document name.');
      return;
    }
    if (this.form.name.trim().length > 160) {
      this.formError.set('Document name cannot exceed 160 characters.');
      return;
    }
    if (!file) {
      this.formError.set('Choose a document file to upload.');
      return;
    }
    if (file.size === 0) {
      this.formError.set('Choose a non-empty document file.');
      return;
    }
    if (this.form.issuedOn && this.form.expiresOn && this.form.expiresOn < this.form.issuedOn) {
      this.dateError.set('Expiry date cannot be earlier than issue date.');
      return;
    }

    const request: UploadVehicleDocumentRequest = {
      vehicleId: this.selectedVehicleId(),
      type: this.form.type,
      name: this.form.name.trim(),
      issuedOn: this.form.issuedOn || null,
      expiresOn: this.form.expiresOn || null,
      file,
    };
    this.saving.set(true);
    this.documentService
      .upload(request)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: () => {
          this.formOpen.set(false);
          this.selectedFile.set(null);
          this.noticeMessage.set('Vehicle document uploaded.');
          this.formOpener?.focus();
          this.formOpener = null;
          this.loadDocuments();
        },
        error: (error: HttpErrorResponse) =>
          this.formError.set(getApiMessage(error, 'Could not upload the vehicle document.')),
      });
  }

  protected downloadDocument(document: VehicleDocument): void {
    if (this.downloadingId()) {
      return;
    }
    this.actionError.set(null);
    this.downloadingId.set(document.id);
    this.documentService
      .download(document.id)
      .pipe(finalize(() => this.downloadingId.set(null)))
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = this.host.nativeElement.ownerDocument.createElement('a');
          link.href = url;
          link.download = document.fileName;
          link.hidden = true;
          this.host.nativeElement.appendChild(link);
          link.click();
          link.remove();
          setTimeout(() => URL.revokeObjectURL(url), 0);
        },
        error: (error: HttpErrorResponse) =>
          this.actionError.set(getApiMessage(error, 'Could not download the vehicle document.')),
      });
  }

  protected archiveDocument(document: VehicleDocument): void {
    if (
      !this.isCompanyOwner() ||
      document.status === VehicleDocumentStatus.Archived ||
      this.archivingId()
    ) {
      return;
    }
    this.actionError.set(null);
    this.archivingId.set(document.id);
    this.documentService
      .archive(document.id)
      .pipe(finalize(() => this.archivingId.set(null)))
      .subscribe({
        next: () => {
          this.noticeMessage.set(`Archived "${document.name}".`);
          this.documentsHeading?.nativeElement.focus();
          this.loadDocuments();
        },
        error: (error: HttpErrorResponse) =>
          this.actionError.set(getApiMessage(error, 'Could not archive the vehicle document.')),
      });
  }

  protected documentTypeLabel(type: VehicleDocumentType): string {
    return this.documentTypes.find((item) => item.value === type)?.label ?? 'Other';
  }

  protected documentStatusLabel(status: VehicleDocumentStatus): string {
    switch (status) {
      case VehicleDocumentStatus.Active:
        return 'Active';
      case VehicleDocumentStatus.Expired:
        return 'Expired';
      case VehicleDocumentStatus.Archived:
        return 'Archived';
      default:
        return 'Unknown';
    }
  }

  protected formatFileSize(bytes: number): string {
    if (bytes < 1024 * 1024) {
      return `${Math.max(1, Math.round(bytes / 1024))} KB`;
    }
    return `${(bytes / (1024 * 1024)).toFixed(1)} MB`;
  }
}
