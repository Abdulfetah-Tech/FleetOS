import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { API_BASE_URL } from '../../core/api/api-config';
import { ExpenseCategory, RevenueSource } from '../../core/finance/finance.models';
import { FinanceManagementComponent } from './finance-management.component';

describe('FinanceManagementComponent', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    window.sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [FinanceManagementComponent],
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
    window.sessionStorage.clear();
  });

  it('loads summary, expenses, and revenues and hides write buttons from non-finance roles', () => {
    window.sessionStorage.setItem(
      'ethiofleet.session',
      JSON.stringify(sessionWithRoles(['ReadOnlyAnalyst'])),
    );
    const fixture = TestBed.createComponent(FinanceManagementComponent);
    fixture.detectChanges();

    http.expectOne('http://api.test/api/v1/vehicles?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/drivers?page=1&pageSize=100').flush({
      items: [],
      page: 1,
      pageSize: 100,
      totalCount: 0,
    });
    http.expectOne('http://api.test/api/v1/finance/summary').flush({
      from: '2026-11-10T00:00:00Z',
      to: '2026-12-10T00:00:00Z',
      byCurrency: [
        { currencyCode: 'ETB', totalRevenue: 25000, totalExpenses: 8000, netProfit: 17000 },
      ],
    });
    http.expectOne('http://api.test/api/v1/finance/expenses?page=1&pageSize=20').flush({
      items: [
        {
          id: 'exp-1',
          organizationId: 'org-1',
          vehicleId: null,
          vehiclePlateNumber: null,
          driverId: null,
          driverName: null,
          tripId: null,
          category: ExpenseCategory.Tolls,
          description: 'Expressway toll',
          amount: 150,
          currencyCode: 'ETB',
          incurredOn: '2026-12-01T08:00:00Z',
          vendor: 'Toll Corp',
          reference: null,
          notes: null,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    http.expectOne('http://api.test/api/v1/finance/revenues?page=1&pageSize=20').flush({
      items: [
        {
          id: 'rev-1',
          organizationId: 'org-1',
          vehicleId: null,
          vehiclePlateNumber: null,
          tripId: null,
          source: RevenueSource.Contract,
          description: 'Monthly logistics contract',
          amount: 25000,
          currencyCode: 'ETB',
          receivedOn: '2026-12-01T08:00:00Z',
          customerName: 'Addis Trading',
          invoiceReference: 'INV-101',
          notes: null,
        },
      ],
      page: 1,
      pageSize: 20,
      totalCount: 1,
    });
    fixture.detectChanges();

    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('17,000.00 ETB');
    expect(text).toContain('Expressway toll');
    expect(text).not.toContain('Log expense');
    expect(text).not.toContain('Log revenue');
  });
});

function sessionWithRoles(roles: string[]) {
  return {
    user: { id: 'u1', email: 'test@ethiofleet.et', organizationId: 'org-1', roles },
    tokens: {
      accessToken: 'token',
      expiresAt: '2026-12-31T23:59:59Z',
      refreshToken: 'refresh',
    },
  };
}
