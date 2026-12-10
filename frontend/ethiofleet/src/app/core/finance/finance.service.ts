import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../api/api-config';
import {
  CreateExpenseRequest,
  CreateRevenueRequest,
  Expense,
  ExpenseCategory,
  ExpensePage,
  FinanceSummary,
  Revenue,
  RevenuePage,
  RevenueSource,
} from './finance.models';

@Injectable({ providedIn: 'root' })
export class FinanceService {
  private readonly http = inject(HttpClient);
  private readonly apiBaseUrl = inject(API_BASE_URL);
  private readonly financeUrl = `${this.apiBaseUrl}/finance`;

  getSummary(from?: string, to?: string): Observable<FinanceSummary> {
    let params = new HttpParams();
    if (from) {
      params = params.set('from', from);
    }
    if (to) {
      params = params.set('to', to);
    }
    return this.http.get<FinanceSummary>(`${this.financeUrl}/summary`, { params });
  }

  listExpenses(
    page: number,
    pageSize: number,
    vehicleId: string | null = null,
    category: ExpenseCategory | null = null,
  ): Observable<ExpensePage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (vehicleId) {
      params = params.set('vehicleId', vehicleId);
    }
    if (category !== null) {
      params = params.set('category', category);
    }
    return this.http.get<ExpensePage>(`${this.financeUrl}/expenses`, { params });
  }

  createExpense(request: CreateExpenseRequest): Observable<Expense> {
    return this.http.post<Expense>(`${this.financeUrl}/expenses`, request);
  }

  deleteExpense(id: string): Observable<void> {
    return this.http.delete<void>(`${this.financeUrl}/expenses/${encodeURIComponent(id)}`);
  }

  listRevenues(
    page: number,
    pageSize: number,
    vehicleId: string | null = null,
    source: RevenueSource | null = null,
  ): Observable<RevenuePage> {
    let params = new HttpParams().set('page', page).set('pageSize', pageSize);
    if (vehicleId) {
      params = params.set('vehicleId', vehicleId);
    }
    if (source !== null) {
      params = params.set('source', source);
    }
    return this.http.get<RevenuePage>(`${this.financeUrl}/revenues`, { params });
  }

  createRevenue(request: CreateRevenueRequest): Observable<Revenue> {
    return this.http.post<Revenue>(`${this.financeUrl}/revenues`, request);
  }

  deleteRevenue(id: string): Observable<void> {
    return this.http.delete<void>(`${this.financeUrl}/revenues/${encodeURIComponent(id)}`);
  }
}
