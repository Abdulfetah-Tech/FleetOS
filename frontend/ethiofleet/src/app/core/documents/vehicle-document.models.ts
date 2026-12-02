export enum VehicleDocumentType {
  Insurance = 1,
  Registration = 2,
  InspectionCertificate = 3,
  Permit = 4,
  Other = 5,
}

export enum VehicleDocumentStatus {
  Active = 1,
  Expired = 2,
  Archived = 3,
}

export interface VehicleDocument {
  id: string;
  organizationId: string;
  vehicleId: string;
  type: VehicleDocumentType;
  name: string;
  fileName: string;
  mediaType: string;
  fileSizeBytes: number;
  issuedOn: string | null;
  expiresOn: string | null;
  status: VehicleDocumentStatus;
  isExpired: boolean;
  checksumSha256: string | null;
  createdAt: string;
}

export interface VehicleDocumentPage {
  items: VehicleDocument[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface UploadVehicleDocumentRequest {
  vehicleId: string;
  type: VehicleDocumentType;
  name: string;
  issuedOn: string | null;
  expiresOn: string | null;
  file: File;
}
