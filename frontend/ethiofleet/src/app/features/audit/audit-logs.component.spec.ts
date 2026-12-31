import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import { AuditLogsComponent } from './audit-logs.component';

describe('AuditLogsComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [AuditLogsComponent],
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

  it('loads and displays audit log entries', () => {
    const fixture = TestBed.createComponent(AuditLogsComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/audit-logs?page=1&pageSize=25').flush({
      items: [
        {
          id: 'log-1',
          organizationId: 'org-1',
          userId: 'user-1',
          action: 'Create',
          entityType: 'Vehicle',
          entityId: 'veh-1',
          occurredAt: '2026-12-01T08:00:00Z',
          succeeded: true,
          ipAddress: '127.0.0.1',
          metadataJson: '{"plate":"ET-3-12345"}',
        },
      ],
      page: 1,
      pageSize: 25,
      totalCount: 1,
    });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Create');
    expect(text).toContain('Vehicle');
    expect(text).toContain('Succeeded');
    expect(text).toContain('127.0.0.1');
  });
});
