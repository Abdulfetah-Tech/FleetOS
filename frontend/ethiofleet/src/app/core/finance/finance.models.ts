export enum ExpenseCategory {
  Tolls = 1,
  Parking = 2,
  Insurance = 3,
  Licensing = 4,
  DriverAllowance = 5,
  SpareParts = 6,
  Cleaning = 7,
  Other = 8,
}

export enum RevenueSource {
  TripFreight = 1,
  Contract = 2,
  Rental = 3,
  Charter = 4,
  Other = 5,
}

export interface Expense {
  id: string;
  organizationId: string;
  vehicleId: string | null;
  vehiclePlateNumber: string | null;
  driverId: string | null;
  driverName: string | null;
  tripId: string | null;
  category: ExpenseCategory;
  description: string;
  amount: number;
  currencyCode: string;
  incurredOn: string;
  vendor: string | null;
  reference: string | null;
  notes: string | null;
}

export interface ExpensePage {
  items: Expense[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateExpenseRequest {
  vehicleId: string | null;
  driverId: string | null;
  tripId: string | null;
  category: ExpenseCategory;
  description: string;
  amount: number;
  incurredOn: string;
  currencyCode: string;
  vendor: string | null;
  reference: string | null;
  notes: string | null;
}

export interface Revenue {
  id: string;
  organizationId: string;
  vehicleId: string | null;
  vehiclePlateNumber: string | null;
  tripId: string | null;
  source: RevenueSource;
  description: string;
  amount: number;
  currencyCode: string;
  receivedOn: string;
  customerName: string | null;
  invoiceReference: string | null;
  notes: string | null;
}

export interface RevenuePage {
  items: Revenue[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface CreateRevenueRequest {
  vehicleId: string | null;
  tripId: string | null;
  source: RevenueSource;
  description: string;
  amount: number;
  receivedOn: string;
  currencyCode: string;
  customerName: string | null;
  invoiceReference: string | null;
  notes: string | null;
}

export interface FinanceCurrencySummary {
  currencyCode: string;
  totalRevenue: number;
  totalExpenses: number;
  netProfit: number;
}

export interface FinanceSummary {
  from: string;
  to: string;
  byCurrency: FinanceCurrencySummary[];
}

export const EXPENSE_CATEGORIES = [
  { value: ExpenseCategory.Tolls, label: 'Tolls' },
  { value: ExpenseCategory.Parking, label: 'Parking' },
  { value: ExpenseCategory.Insurance, label: 'Insurance' },
  { value: ExpenseCategory.Licensing, label: 'Licensing' },
  { value: ExpenseCategory.DriverAllowance, label: 'Driver allowance' },
  { value: ExpenseCategory.SpareParts, label: 'Spare parts' },
  { value: ExpenseCategory.Cleaning, label: 'Cleaning' },
  { value: ExpenseCategory.Other, label: 'Other' },
] as const;

export const REVENUE_SOURCES = [
  { value: RevenueSource.TripFreight, label: 'Trip freight' },
  { value: RevenueSource.Contract, label: 'Contract' },
  { value: RevenueSource.Rental, label: 'Rental' },
  { value: RevenueSource.Charter, label: 'Charter' },
  { value: RevenueSource.Other, label: 'Other' },
] as const;
