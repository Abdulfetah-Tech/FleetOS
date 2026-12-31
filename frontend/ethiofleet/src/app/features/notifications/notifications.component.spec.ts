import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import {
  NotificationSeverity,
  NotificationType,
} from '../../core/notifications/notification.models';
import { NotificationsComponent } from './notifications.component';

describe('NotificationsComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [NotificationsComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: API_BASE_URL, useValue: 'http://api.test/api/v1' },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
  });

  it('loads notifications and marks an unread notification as read', () => {
    const fixture = TestBed.createComponent(NotificationsComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/notifications?page=1&pageSize=20&unreadOnly=false').flush({
      items: [
        {
          id: 'n-1',
          organizationId: 'org-1',
          type: NotificationType.MaintenanceDue,
          severity: NotificationSeverity.Warning,
          title: 'Oil change due',
          message: 'Vehicle ET-3-22222 is due for oil change.',
          createdAt: '2026-12-01T08:00:00Z',
          readAt: null,
          isRead: false,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
      unreadCount: 1,
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('Oil change due');

    const markBtn = fixture.nativeElement.querySelector('tbody .text-button') as HTMLButtonElement;
    markBtn.click();

    const postReq = http.expectOne('http://api.test/api/v1/notifications/n-1/read');
    expect(postReq.request.method).toBe('POST');
    postReq.flush(null);

    http.expectOne('http://api.test/api/v1/notifications?page=1&pageSize=20&unreadOnly=false').flush({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
      unreadCount: 0,
    });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('0 unread');
  });
});
