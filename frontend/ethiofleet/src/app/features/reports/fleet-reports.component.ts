import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { FleetReport } from '../../core/reports/report.models';
import { ReportService } from '../../core/reports/report.service';

@Component({
  selector: 'app-fleet-reports',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'fleet-reports' },
  templateUrl: './fleet-reports.component.html',
})
export class FleetReportsComponent implements OnInit {
  private readonly reportService = inject(ReportService);

  protected readonly report = signal<FleetReport | null>(null);
  protected readonly loading = signal(false);
  protected readonly exporting = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly exportError = signal<string | null>(null);

  protected fromDate = defaultFromDate();
  protected toDate = defaultToDate();

  protected readonly costsByCurrency = computed(() => this.report()?.costsByCurrency ?? []);
  protected readonly vehicleCosts = computed(() => this.report()?.vehicleCosts ?? []);
  protected readonly utilization = computed(() => this.report()?.utilization ?? []);

  ngOnInit(): void {
    this.loadReport();
  }

  loadReport(): void {
    if (!this.fromDate || !this.toDate) {
      this.errorMessage.set('Select both start and end dates.');
      return;
    }
    this.loading.set(true);
    this.errorMessage.set(null);
    this.reportService
      .get(new Date(this.fromDate).toISOString(), new Date(`${this.toDate}T23:59:59Z`).toISOString())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (data) => this.report.set(data),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load fleet report.'));
        },
      });
  }

  exportCsv(): void {
    if (!this.fromDate || !this.toDate) {
      this.exportError.set('Select both start and end dates.');
      return;
    }
    this.exporting.set(true);
    this.exportError.set(null);
    this.reportService
      .exportCsv(
        new Date(this.fromDate).toISOString(),
        new Date(`${this.toDate}T23:59:59Z`).toISOString(),
      )
      .pipe(finalize(() => this.exporting.set(false)))
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = `ethiofleet-report-${this.fromDate}-to-${this.toDate}.csv`;
          link.click();
          URL.revokeObjectURL(url);
        },
        error: (err: HttpErrorResponse) => {
          this.exportError.set(getApiMessage(err, 'Unable to export CSV report.'));
        },
      });
  }

  formatAmount(value: number): string {
    return value.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  }
}

function defaultToDate(): string {
  return new Date().toISOString().slice(0, 10);
}

function defaultFromDate(): string {
  const date = new Date();
  date.setDate(date.getDate() - 30);
  return date.toISOString().slice(0, 10);
}
