export enum InspectionStatus {
  InProgress = 1,
  Passed = 2,
  Failed = 3,
}

export enum InspectionResult {
  Pass = 1,
  Fail = 2,
  NotApplicable = 3,
}

export interface InspectionChecklistItemDefinition {
  key: string;
  label: string;
  isCritical: boolean;
}

export interface InspectionItemResponse {
  key: string;
  result: InspectionResult;
  notes: string | null;
}

export interface Inspection {
  id: string;
  organizationId: string;
  vehicleId: string;
  vehiclePlateNumber: string;
  inspectorUserId: string | null;
  inspectedAt: string;
  odometer: number;
  checklistVersion: string;
  checklistItems: InspectionChecklistItemDefinition[];
  responses: InspectionItemResponse[];
  status: InspectionStatus;
  requiresVehicleOutOfService: boolean;
  completedAt: string | null;
  notes: string | null;
}

export interface InspectionPage {
  items: Inspection[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateInspectionRequest {
  vehicleId: string;
  odometer: number;
  checklistVersion: string;
  checklistItems: InspectionChecklistItemDefinition[];
  notes: string | null;
}

export interface InspectionItemResponseRequest {
  key: string;
  result: InspectionResult;
  notes: string | null;
}

export interface CompleteInspectionRequest {
  responses: InspectionItemResponseRequest[];
}

export const DEFAULT_CHECKLIST_ITEMS: InspectionChecklistItemDefinition[] = [
  { key: 'brakes', label: 'Brakes & brake fluid', isCritical: true },
  { key: 'tires', label: 'Tires & tread depth', isCritical: true },
  { key: 'lights', label: 'Headlights, brake lights & indicators', isCritical: true },
  { key: 'fluids', label: 'Engine oil & coolant levels', isCritical: false },
  { key: 'safety-kit', label: 'First-aid kit & warning triangle', isCritical: false },
];

export const INSPECTION_RESULTS = [
  { value: InspectionResult.Pass, label: 'Pass' },
  { value: InspectionResult.Fail, label: 'Fail' },
  { value: InspectionResult.NotApplicable, label: 'N/A' },
] as const;
