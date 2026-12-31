import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import { AuditLogPage } from '../../core/audit/audit-log.models';
import { AuditLogService } from '../../core/audit/audit-log.service';

@Component({
  selector: 'app-audit-logs',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'audit-logs-page' },
  templateUrl: './audit-logs.component.html',
})
export class AuditLogsComponent implements OnInit {
  private readonly auditLogService = inject(AuditLogService);

  protected readonly auditPage = signal<AuditLogPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(25);

  protected entityTypeFilter = '';
  protected actionFilter = '';

  protected readonly logs = computed(() => this.auditPage()?.items ?? []);
  protected readonly totalPages = computed(() => {
    const p = this.auditPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  ngOnInit(): void {
    this.loadLogs();
  }

  loadLogs(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.auditLogService
      .list(
        this.page(),
        this.pageSize(),
        this.entityTypeFilter.trim() || null,
        this.actionFilter.trim() || null,
      )
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.auditPage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load audit logs.'));
        },
      });
  }

  applyFilter(): void {
    this.page.set(1);
    this.loadLogs();
  }

  previousPage(): void {
    if (this.page() <= 1 || this.loading()) {
      return;
    }
    this.page.update((p) => p - 1);
    this.loadLogs();
  }

  nextPage(): void {
    if (this.page() >= this.totalPages() || this.loading()) {
      return;
    }
    this.page.update((p) => p + 1);
    this.loadLogs();
  }

  formatDate(value: string): string {
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
  }
}
