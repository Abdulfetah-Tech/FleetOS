export enum IncidentType {
  Accident = 1,
  Mechanical = 2,
  Traffic = 3,
  Theft = 4,
  Damage = 5,
  Other = 6,
}

export enum IncidentSeverity {
  Low = 1,
  Medium = 2,
  High = 3,
  Critical = 4,
}

export enum IncidentStatus {
  Open = 1,
  UnderInvestigation = 2,
  Resolved = 3,
  Closed = 4,
}

export interface Incident {
  id: string;
  organizationId: string;
  vehicleId: string;
  vehiclePlateNumber: string;
  driverId: string | null;
  driverName: string | null;
  type: IncidentType;
  severity: IncidentSeverity;
  occurredAt: string;
  location: string;
  description: string;
  estimatedCost: number | null;
  actualCost: number | null;
  currencyCode: string;
  status: IncidentStatus;
  resolutionNotes: string | null;
  resolvedAt: string | null;
}

export interface IncidentPage {
  items: Incident[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateIncidentRequest {
  vehicleId: string;
  driverId: string | null;
  type: IncidentType;
  severity: IncidentSeverity;
  occurredAt: string;
  location: string;
  description: string;
  estimatedCost: number | null;
  currencyCode: string;
}

export interface UpdateIncidentStatusRequest {
  status: IncidentStatus;
  resolutionNotes: string | null;
  actualCost: number | null;
}

export const INCIDENT_TYPES = [
  { value: IncidentType.Accident, label: 'Accident' },
  { value: IncidentType.Mechanical, label: 'Mechanical' },
  { value: IncidentType.Traffic, label: 'Traffic' },
  { value: IncidentType.Theft, label: 'Theft' },
  { value: IncidentType.Damage, label: 'Damage' },
  { value: IncidentType.Other, label: 'Other' },
] as const;

export const INCIDENT_SEVERITIES = [
  { value: IncidentSeverity.Low, label: 'Low' },
  { value: IncidentSeverity.Medium, label: 'Medium' },
  { value: IncidentSeverity.High, label: 'High' },
  { value: IncidentSeverity.Critical, label: 'Critical' },
] as const;

export const INCIDENT_STATUSES = [
  { value: IncidentStatus.Open, label: 'Open' },
  { value: IncidentStatus.UnderInvestigation, label: 'Under investigation' },
  { value: IncidentStatus.Resolved, label: 'Resolved' },
  { value: IncidentStatus.Closed, label: 'Closed' },
] as const;
