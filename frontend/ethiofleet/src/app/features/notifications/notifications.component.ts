import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { finalize } from 'rxjs';
import { getApiMessage } from '../../core/api/api-error';
import {
  FleetNotification,
  NotificationPage,
  NotificationSeverity,
  NotificationType,
} from '../../core/notifications/notification.models';
import { NotificationService } from '../../core/notifications/notification.service';

@Component({
  selector: 'app-notifications',
  standalone: true,
  imports: [FormsModule],
  host: { class: 'notifications-page' },
  templateUrl: './notifications.component.html',
})
export class NotificationsComponent implements OnInit {
  private readonly notificationService = inject(NotificationService);

  protected readonly notificationPage = signal<NotificationPage | null>(null);
  protected readonly loading = signal(false);
  protected readonly markingId = signal<string | null>(null);
  protected readonly errorMessage = signal<string | null>(null);
  protected readonly actionError = signal<string | null>(null);
  protected readonly unreadOnly = signal(false);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);

  protected readonly items = computed(() => this.notificationPage()?.items ?? []);
  protected readonly unreadCount = computed(() => this.notificationPage()?.unreadCount ?? 0);
  protected readonly totalPages = computed(() => {
    const p = this.notificationPage();
    return p ? Math.max(1, Math.ceil(p.totalCount / p.pageSize)) : 1;
  });

  ngOnInit(): void {
    this.loadNotifications();
  }

  loadNotifications(): void {
    this.loading.set(true);
    this.errorMessage.set(null);
    this.notificationService
      .list(this.page(), this.pageSize(), this.unreadOnly())
      .pipe(finalize(() => this.loading.set(false)))
      .subscribe({
        next: (page) => this.notificationPage.set(page),
        error: (err: HttpErrorResponse) => {
          this.errorMessage.set(getApiMessage(err, 'Unable to load notifications.'));
        },
      });
  }

  toggleUnreadOnly(value: boolean): void {
    this.unreadOnly.set(value);
    this.page.set(1);
    this.loadNotifications();
  }

  markRead(item: FleetNotification): void {
    if (item.isRead || this.markingId()) {
      return;
    }
    this.markingId.set(item.id);
    this.actionError.set(null);
    this.notificationService
      .markRead(item.id)
      .pipe(finalize(() => this.markingId.set(null)))
      .subscribe({
        next: () => this.loadNotifications(),
        error: (err: HttpErrorResponse) => {
          this.actionError.set(getApiMessage(err, 'Unable to mark notification as read.'));
        },
      });
  }

  previousPage(): void {
    if (this.page() <= 1 || this.loading()) {
      return;
    }
    this.page.update((p) => p - 1);
    this.loadNotifications();
  }

  nextPage(): void {
    if (this.page() >= this.totalPages() || this.loading()) {
      return;
    }
    this.page.update((p) => p + 1);
    this.loadNotifications();
  }

  typeLabel(type: NotificationType): string {
    switch (type) {
      case NotificationType.VehicleDocumentExpiry:
        return 'Document expiry';
      case NotificationType.MaintenanceDue:
        return 'Maintenance due';
      default:
        return 'Alert';
    }
  }

  severityLabel(severity: NotificationSeverity): string {
    switch (severity) {
      case NotificationSeverity.Information:
        return 'Info';
      case NotificationSeverity.Warning:
        return 'Warning';
      case NotificationSeverity.Critical:
        return 'Critical';
      default:
        return 'Info';
    }
  }

  formatDate(value: string): string {
    const parsed = new Date(value);
    return Number.isNaN(parsed.getTime()) ? value : parsed.toLocaleString();
  }
}
