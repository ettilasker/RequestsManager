import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { Subject, of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { PagedResult, RequestQuery, RequestsSummary, ServiceRequest } from '../core/api-models';
import { RequestsApiService } from '../core/requests-api.service';
import { RequestsStore } from './requests.store';

/** בקשת getPage שנשלחה ל-API המדומה; התשובה נשלטת ידנית מהבדיקה. */
interface PageCall {
  query: RequestQuery;
  response: Subject<PagedResult<ServiceRequest>>;
}

const page = (ids: number[]): PagedResult<ServiceRequest> => ({
  items: ids.map((id) => ({
    id,
    title: `פנייה ${id}`,
    organizationName: 'ארגון',
    status: 'New',
    priority: 'Low',
    assignedTo: null,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    version: 1,
  })),
  page: 1,
  pageSize: 20,
  totalCount: ids.length,
  totalPages: 1,
});

describe('RequestsStore', () => {
  let calls: PageCall[];
  let store: RequestsStore;

  beforeEach(() => {
    vi.useFakeTimers();
    calls = [];

    const api: Partial<RequestsApiService> = {
      getPage: (query) => {
        const response = new Subject<PagedResult<ServiceRequest>>();
        calls.push({ query, response });
        return response;
      },
      getSummary: () => of({} as RequestsSummary),
      getFilterOptions: () => of({ organizations: [], assignees: [] }),
      getStatusTransitions: () => of([]),
    };

    TestBed.configureTestingModule({
      providers: [RequestsStore, { provide: RequestsApiService, useValue: api }],
    });
    store = TestBed.inject(RequestsStore);
  });

  afterEach(() => vi.useRealTimers());

  const lastCall = () => calls[calls.length - 1];

  it('loads the first page on start: Loading ⇒ data', () => {
    expect(calls).toHaveLength(1);
    expect(store.list().loading).toBe(true);

    calls[0].response.next(page([1, 2]));

    expect(store.list().loading).toBe(false);
    expect(store.list().data?.items.map((r) => r.id)).toEqual([1, 2]);
  });

  it('debounces search: a single request, with the final term, only after typing stops', () => {
    store.search('ע');
    store.search('ער');
    store.search('ערעור');

    vi.advanceTimersByTime(RequestsStore.searchDebounceMs - 1);
    expect(calls).toHaveLength(1); // עדיין רק הטעינה הראשונית

    vi.advanceTimersByTime(1);
    expect(calls).toHaveLength(2);
    expect(lastCall().query.search).toBe('ערעור');
  });

  it('does not send a request when the search term did not really change', () => {
    store.search('ערעור');
    vi.advanceTimersByTime(RequestsStore.searchDebounceMs);
    expect(calls).toHaveLength(2);

    store.search('ערעור '); // רק רווח בסוף
    vi.advanceTimersByTime(RequestsStore.searchDebounceMs);
    expect(calls).toHaveLength(2);
  });

  it('cancels the previous in-flight request when the query changes (switchMap), so a late response is ignored', () => {
    const first = calls[0];

    store.setFilters({ status: ['New'] });

    expect(calls).toHaveLength(2);
    expect(first.response.observed).toBe(false); // בוטל: HttpClient מבצע abort לבקשה

    first.response.next(page([999])); // תשובה ישנה שמגיעה באיחור
    expect(store.list().data).toBeNull();

    lastCall().response.next(page([7]));
    expect(store.list().data?.items.map((r) => r.id)).toEqual([7]);
  });

  it('keeps the previous page visible while the next one loads', () => {
    calls[0].response.next(page([1]));

    store.goToPage(2);

    expect(store.list().loading).toBe(true);
    expect(store.list().data?.items.map((r) => r.id)).toEqual([1]);
  });

  it('returns to page 1 when a filter changes', () => {
    store.goToPage(5);
    expect(lastCall().query.page).toBe(5);

    store.setFilters({ priority: ['High'] });

    expect(lastCall().query.page).toBe(1);
    expect(lastCall().query.priority).toEqual(['High']);
  });

  it('toggles sort direction on the same column and starts a new column ascending', () => {
    store.sortBy('title');
    expect([lastCall().query.sortBy, lastCall().query.sortDirection]).toEqual(['title', 'asc']);

    store.sortBy('title');
    expect(lastCall().query.sortDirection).toBe('desc');
  });

  it('shows an error state, and a retry loads again (the stream survives the error)', () => {
    calls[0].response.error(
      new HttpErrorResponse({ status: 500, error: { traceId: 'trace-123' } }),
    );

    expect(store.list().loading).toBe(false);
    expect(store.list().error).toContain('trace-123');

    store.retryList();
    lastCall().response.next(page([3]));

    expect(store.list().error).toBeNull();
    expect(store.list().data?.items.map((r) => r.id)).toEqual([3]);
  });
});
