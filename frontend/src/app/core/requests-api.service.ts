import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  FilterOptions,
  PagedResult,
  RequestQuery,
  RequestStatus,
  RequestsSummary,
  ServiceRequest,
  StatusChange,
  StatusTransition,
} from './api-models';

/**
 * גישה ל-API בלבד: בניית בקשות HTTP ותרגום מצב ה-UI לחוזה של השרת.
 * אין כאן מצב (State) ואין לוגיקת תצוגה.
 */
@Injectable({ providedIn: 'root' })
export class RequestsApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/requests';

  getPage(query: RequestQuery): Observable<PagedResult<ServiceRequest>> {
    return this.http.get<PagedResult<ServiceRequest>>(this.baseUrl, { params: toHttpParams(query) });
  }

  getSummary(): Observable<RequestsSummary> {
    return this.http.get<RequestsSummary>(`${this.baseUrl}/summary`);
  }

  getFilterOptions(): Observable<FilterOptions> {
    return this.http.get<FilterOptions>(`${this.baseUrl}/filter-options`);
  }

  getStatusTransitions(): Observable<StatusTransition[]> {
    return this.http.get<StatusTransition[]>(`${this.baseUrl}/status-transitions`);
  }

  getHistory(id: number): Observable<StatusChange[]> {
    return this.http.get<StatusChange[]>(`${this.baseUrl}/${id}/history`);
  }

  /** version = הגרסה שהמשתמש ראה. אם הפנייה השתנתה מאז, השרת מחזיר 409. */
  updateStatus(id: number, newStatus: RequestStatus, version: number, changedBy: string): Observable<ServiceRequest> {
    return this.http.patch<ServiceRequest>(`${this.baseUrl}/${id}/status`, { newStatus, version, changedBy });
  }
}

function toHttpParams(query: RequestQuery): HttpParams {
  let params = new HttpParams()
    .set('page', query.page)
    .set('pageSize', query.pageSize)
    .set('sortBy', query.sortBy)
    .set('sortDirection', query.sortDirection);

  for (const status of query.status) params = params.append('status', status);
  for (const priority of query.priority) params = params.append('priority', priority);

  const search = query.search.trim();
  if (search) params = params.set('search', search);
  if (query.organizationName) params = params.set('organizationName', query.organizationName);
  if (query.assignedTo) params = params.set('assignedTo', query.assignedTo);

  // השרת מצפה לטווח חצי-פתוח [from, to). המשתמש בוחר ימים כוללים לפי שעון ישראל,
  // ולכן "עד" נשלח כחצות של היום שאחרי היום האחרון שנבחר.
  if (query.createdFrom) params = params.set('createdFrom', localMidnightIso(query.createdFrom, 0));
  if (query.createdTo) params = params.set('createdTo', localMidnightIso(query.createdTo, 1));

  return params;
}

/** 'yyyy-MM-dd' (שעון מקומי) + addDays ⇒ רגע חצות המקומית כ-ISO-8601 (UTC). */
export function localMidnightIso(date: string, addDays: number): string {
  const [year, month, day] = date.split('-').map(Number);
  return new Date(year, month - 1, day + addDays).toISOString();
}
