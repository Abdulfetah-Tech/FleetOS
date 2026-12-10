import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { AuthService } from '../../core/auth/auth.service';
import { DriverPage } from '../../core/drivers/driver.models';
import { DriverService } from '../../core/drivers/driver.service';
import {
  CreateExpenseRequest,
  CreateRevenueRequest,
  EXPENSE_CATEGORIES,
  ExpenseCategory,
  ExpensePage,
  FinanceSummary,
  REVENUE_SOURCES,
  RevenuePage,
  RevenueSource,
} from '../../core/finance/finance.models';
import { FinanceService } from '../../core/finance/finance.service';
import { VehiclePage } from '../../core/vehicles/vehicle.models';
import { VehicleService } from '../../core/vehicles/vehicle.service';

@Component({
  selector: 'app-finance-management',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'finance-management' },
  templateUrl: './finance-management.component.html',
})
export class FinanceManagementComponent implements OnInit {
  private readonly financeService = inject(FinanceService);
  private readonly vehicleService = inject(VehicleService);
  private readonly driverService = inject(DriverService);
  private readonly auth = inject(AuthService);

  protected readonly activeTab = signal<'expenses' | 'revenues'>('expenses');
  protected readonly summary = signal<FinanceSummary | null>(null);
  protected readonly expensePage = signal<ExpensePage | null>(null);
  protected readonly revenuePage = signal<RevenuePage | null>(null);
  protected readonly vehiclePage = signal<VehiclePage | null>(null);
  protected readonly driverPage = signal<DriverPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly saving = signal(false);
  protected readonly deletingId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly formError = signal<string | null>(null);
  protected readonly noticeMessage = signal<string | null>(null);
  protected readonly expenseFormOpen = signal(false);
  protected readonly revenueFormOpen = signal(false);
  protected readonly expensePageNum = signal(1);
  protected readonly revenuePageNum = signal(1);
  protected readonly pageSize = 20;

  protected readonly expenseCategories = EXPENSE_CATEGORIES;
  protected readonly revenueSources = REVENUE_SOURCES;

  protected readonly expenseForm = {
    vehicleId: '',
    driverId: '',
    category: ExpenseCategory.Tolls,
    description: '',
    amount: 0,
    incurredOn: localDateTimeValue(),
    currencyCode: 'ETB',
    vendor: '',
    reference: '',
    notes: '',
  };

  protected readonly revenueForm = {
    vehicleId: '',
    source: RevenueSource.TripFreight,
    description: '',
    amount: 0,
    receivedOn: localDateTimeValue(),
    currencyCode: 'ETB',
    customerName: '',
    invoiceReference: '',
    notes: '',
  };

  protected readonly isFinanceManager = computed(() => this.auth.isFinanceManager());
  protected readonly summaryRows = computed(() => this.summary()?.byCurrency ?? []);
  protected readonly expenses = computed(() => this.expensePage()?.items ?? []);
  protected readonly revenues = computed(() => this.revenuePage()?.items ?? []);

  protected readonly totalExpensePages = computed(() => {
    const p = this.expensePage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  protected readonly totalRevenuePages = computed(() => {
    const p = this.revenuePage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  ngOnInit(): void {
    this.loadVehiclesAndDrivers();
    this.loadAll();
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

  loadAll(): void {
    this.loadSummary();
    this.loadExpenses();
    this.loadRevenues();
  }

  loadSummary(): void {
    this.financeService.getSummary().subscribe({
      next: (data) => this.summary.set(data),
      error: () => {},
    });
  }

  loadExpenses(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.financeService
      .listExpenses(this.expensePageNum(), this.pageSize)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.expensePage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load expenses.'));
        },
      });
  }

  loadRevenues(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.financeService
      .listRevenues(this.revenuePageNum(), this.pageSize)
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.revenuePage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load revenues.'));
        },
      });
  }

  openExpenseForm(): void {
    this.activeTab.set('expenses');
    this.revenueFormOpen.set(false);
    this.expenseFormOpen.set(true);
    this.formError.set(null);
    this.noticeMessage.set(null);
    this.expenseForm.vehicleId = '';
    this.expenseForm.driverId = '';
    this.expenseForm.category = ExpenseCategory.Tolls;
    this.expenseForm.description = '';
    this.expenseForm.amount = 0;
    this.expenseForm.incurredOn = localDateTimeValue();
    this.expenseForm.currencyCode = 'ETB';
    this.expenseForm.vendor = '';
    this.expenseForm.reference = '';
    this.expenseForm.notes = '';
  }

  openRevenueForm(): void {
    this.activeTab.set('revenues');
    this.expenseFormOpen.set(false);
    this.revenueFormOpen.set(true);
    this.formError.set(null);
    this.noticeMessage.set(null);
    this.revenueForm.vehicleId = '';
    this.revenueForm.source = RevenueSource.TripFreight;
    this.revenueForm.description = '';
    this.revenueForm.amount = 0;
    this.revenueForm.receivedOn = localDateTimeValue();
    this.revenueForm.currencyCode = 'ETB';
    this.revenueForm.customerName = '';
    this.revenueForm.invoiceReference = '';
    this.revenueForm.notes = '';
  }

  closeForms(): void {
    this.expenseFormOpen.set(false);
    this.revenueFormOpen.set(false);
    this.formError.set(null);
  }

  submitExpense(): void {
    if (!this.expenseForm.description.trim()) {
      this.formError.set('Description is required.');
      return;
    }
    if (Number(this.expenseForm.amount) <= 0) {
      this.formError.set('Amount must be greater than zero.');
      return;
    }

    const request: CreateExpenseRequest = {
      vehicleId: this.expenseForm.vehicleId || null,
      driverId: this.expenseForm.driverId || null,
      tripId: null,
      category: Number(this.expenseForm.category) as ExpenseCategory,
      description: this.expenseForm.description.trim(),
      amount: Number(this.expenseForm.amount),
      incurredOn: new Date(this.expenseForm.incurredOn).toISOString(),
      currencyCode: this.expenseForm.currencyCode.trim() || 'ETB',
      vendor: this.expenseForm.vendor.trim() || null,
      reference: this.expenseForm.reference.trim() || null,
      notes: this.expenseForm.notes.trim() || null,
    };

    this.saving.set(true);
    this.formError.set(null);
    this.financeService
      .createExpense(request)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (created) => {
          this.expenseFormOpen.set(false);
          this.noticeMessage.set(
            `Recorded expense "${created.description}" (${this.formatAmount(created.amount)} ${created.currencyCode}).`,
          );
          this.loadExpenses();
          this.loadSummary();
        },
        error: (err: HttpErrorResponse) => {
          this.formError.set(getApiMessage(err, 'Unable to record expense.'));
        },
      });
  }

  submitRevenue(): void {
    if (!this.revenueForm.description.trim()) {
      this.formError.set('Description is required.');
      return;
    }
    if (Number(this.revenueForm.amount) <= 0) {
      this.formError.set('Amount must be greater than zero.');
      return;
    }

    const request: CreateRevenueRequest = {
      vehicleId: this.revenueForm.vehicleId || null,
      tripId: null,
      source: Number(this.revenueForm.source) as RevenueSource,
      description: this.revenueForm.description.trim(),
      amount: Number(this.revenueForm.amount),
      receivedOn: new Date(this.revenueForm.receivedOn).toISOString(),
      currencyCode: this.revenueForm.currencyCode.trim() || 'ETB',
      customerName: this.revenueForm.customerName.trim() || null,
      invoiceReference: this.revenueForm.invoiceReference.trim() || null,
      notes: this.revenueForm.notes.trim() || null,
    };

    this.saving.set(true);
    this.formError.set(null);
    this.financeService
      .createRevenue(request)
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (created) => {
          this.revenueFormOpen.set(false);
          this.noticeMessage.set(
            `Recorded revenue "${created.description}" (${this.formatAmount(created.amount)} ${created.currencyCode}).`,
          );
          this.loadRevenues();
          this.loadSummary();
        },
        error: (err: HttpErrorResponse) => {
          this.formError.set(getApiMessage(err, 'Unable to record revenue.'));
        },
      });
  }

  deleteExpense(id: string): void {
    this.deletingId.set(id);
    this.financeService
      .deleteExpense(id)
      .pipe(finalize(() => this.deletingId.set(null)))
      .subscribe({
        next: () => {
          this.noticeMessage.set('Expense removed.');
          this.loadExpenses();
          this.loadSummary();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to remove expense.'));
        },
      });
  }

  deleteRevenue(id: string): void {
    this.deletingId.set(id);
    this.financeService
      .deleteRevenue(id)
      .pipe(finalize(() => this.deletingId.set(null)))
      .subscribe({
        next: () => {
          this.noticeMessage.set('Revenue removed.');
          this.loadRevenues();
          this.loadSummary();
        },
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to remove revenue.'));
        },
      });
  }

  categoryLabel(category: ExpenseCategory): string {
    return this.expenseCategories.find((c) => c.value === category)?.label ?? 'Other';
  }

  sourceLabel(source: RevenueSource): string {
    return this.revenueSources.find((s) => s.value === source)?.label ?? 'Other';
  }

  formatAmount(value: number): string {
    return value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }

  formatDate(value: string): string {
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleDateString();
  }
}

function localDateTimeValue(): string {
  const now = new Date();
  const offset = now.getTimezoneOffset() * 60000;
  return new Date(now.getTime() - offset).toISOString().slice(0, 16);
}
