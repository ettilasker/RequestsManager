import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Observable, of, throwError } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { PagedResult, RequestsSummary, ServiceRequest } from '../core/api-models';
import { CurrentUserService } from '../core/current-user.service';
import { RequestsApiService } from '../core/requests-api.service';
import { RequestsPage } from './requests-page';

/**
 * בדיקות רכיב: המסך המלא מוצג ב-DOM (jsdom) מול API מדומה,
 * ובודקים את מה שהמשתמש רואה: טבלה, מצב ריק, מצב שגיאה, ותרחיש 409.
 */
const request = (overrides: Partial<ServiceRequest> = {}): ServiceRequest => ({
  id: 42,
  title: 'ערעור על החלטה',
  organizationName: 'כרמל תעשיות בע"מ',
  status: 'InProgress',
  priority: 'High',
  assignedTo: 'דנה כהן',
  createdAt: '2026-01-01T08:00:00Z',
  updatedAt: '2026-01-02T08:00:00Z',
  version: 3,
  ...overrides,
});

const pageOf = (items: ServiceRequest[]): PagedResult<ServiceRequest> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  totalPages: items.length ? 1 : 0,
});

const summary: RequestsSummary = {
  totalCount: 100000,
  openCount: 45982,
  byStatus: [
    { status: 'New', count: 10400 },
    { status: 'InProgress', count: 20389 },
    { status: 'Waiting', count: 15193 },
    { status: 'Completed', count: 54018 },
  ],
  byPriority: [
    { priority: 'Low', count: 39989 },
    { priority: 'Medium', count: 40105 },
    { priority: 'High', count: 19906 },
  ],
  generatedAt: '2026-12-03T08:00:00Z',
};

describe('RequestsPage', () => {
  let getPage: ReturnType<typeof vi.fn<(...args: unknown[]) => Observable<PagedResult<ServiceRequest>>>>;
  let updateStatus: ReturnType<typeof vi.fn<(...args: unknown[]) => Observable<ServiceRequest>>>;
  let fixture: ComponentFixture<RequestsPage>;

  const render = async () => {
    fixture = TestBed.createComponent(RequestsPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  };

  beforeEach(() => {
    localStorage.clear();
    getPage = vi.fn(() => of(pageOf([request()])));
    updateStatus = vi.fn();

    TestBed.configureTestingModule({
      imports: [RequestsPage],
      providers: [
        {
          provide: RequestsApiService,
          useValue: {
            getPage,
            updateStatus,
            getSummary: () => of(summary),
            getFilterOptions: () => of({ organizations: ['כרמל תעשיות בע"מ'], assignees: ['דנה כהן', 'יוסי לוי'] }),
            getStatusTransitions: () =>
              of([
                { status: 'New', allowedNext: ['InProgress'] },
                { status: 'InProgress', allowedNext: ['Waiting', 'Completed'] },
                { status: 'Waiting', allowedNext: ['InProgress', 'Completed'] },
                { status: 'Completed', allowedNext: [] },
              ]),
            getHistory: () => of([]),
          } satisfies Partial<RequestsApiService>,
        },
      ],
    });
  });

  it('shows the results table and the summary', async () => {
    const page = await render();

    const rows = page.querySelectorAll('tbody tr');
    expect(rows).toHaveLength(1);
    expect(rows[0].textContent).toContain('ערעור על החלטה');
    expect(rows[0].textContent).toContain('בטיפול');
    expect(page.querySelector('app-summary-panel')?.textContent).toContain('45,982');
  });

  it('shows an empty state when nothing matches the filters', async () => {
    getPage.mockReturnValue(of(pageOf([])));

    const page = await render();

    expect(page.querySelector('table')).toBeNull();
    expect(page.textContent).toContain('לא נמצאו פניות');
  });

  it('shows an error state with a retry button when loading fails', async () => {
    getPage.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })));

    const page = await render();
    expect(page.querySelector('[role=alert]')?.textContent).toContain('לא ניתן להתחבר לשרת');

    (page.querySelector('[role=alert] button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(page.querySelectorAll('tbody tr')).toHaveLength(1);
  });

  it('on 409 Conflict: shows the current state from the server and explains what happened', async () => {
    TestBed.inject(CurrentUserService).set('דנה כהן');
    const current = request({ status: 'Waiting', version: 4 });
    updateStatus.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'Concurrency conflict', current } })),
    );
    const page = await render();

    // פתיחת פרטי הפנייה ובחירת סטטוס חדש
    (page.querySelector('tbody tr') as HTMLElement).click();
    await fixture.whenStable();
    const select = page.querySelector('app-request-details select') as HTMLSelectElement;
    select.value = 'Completed';
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    (page.querySelector('app-request-details .status-form button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(updateStatus).toHaveBeenCalledWith(42, 'Completed', 3, 'דנה כהן'); // נשלחה הגרסה שהמשתמש ראה
    const details = page.querySelector('app-request-details') as HTMLElement;
    expect(details.querySelector('.alert-conflict')?.textContent).toContain('עודכנה בינתיים על ידי משתמש אחר');
    expect(details.querySelector('.props')?.textContent).toContain('ממתינה'); // המצב העדכני מוצג
    expect(details.querySelector('.props')?.textContent).toContain('4'); // הגרסה העדכנית
  });

  it('does not allow a status update before a current user is chosen', async () => {
    const page = await render();

    (page.querySelector('tbody tr') as HTMLElement).click();
    await fixture.whenStable();

    expect(page.querySelector('app-request-details .hint')?.textContent).toContain('משתמש נוכחי');
    expect((page.querySelector('app-request-details .status-form button') as HTMLButtonElement).disabled).toBe(true);
  });
});
