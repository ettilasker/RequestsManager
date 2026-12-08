import { Injectable, Signal, computed, inject } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { BehaviorSubject, Subject, catchError, debounceTime, distinctUntilChanged, map, merge, of } from 'rxjs';
import {
  DEFAULT_QUERY,
  FilterOptions,
  PagedResult,
  RequestFilters,
  RequestQuery,
  RequestStatus,
  RequestsSummary,
  ServiceRequest,
  SortField,
} from '../core/api-models';
import { LoadState, initialLoadState, switchMapToLoadState } from '../core/load-state';
import { RequestsApiService } from '../core/requests-api.service';

/**
 * מצב מסך הפניות: השאילתה הנוכחית, הרשימה, הנתונים המסכמים ונתוני העזר.
 * מסופק ברמת רכיב המסך (providers), ולכן נוצר ונהרס יחד איתו.
 *
 * הזרימה: פעולות משתמש ⇒ query$ ⇒ switchMap ⇒ HTTP ⇒ LoadState ⇒ Signal ⇒ תבנית.
 * כל הסינון, המיון והדפדוף מתבצעים בשרת; כאן נשמרים רק פרמטרי השאילתה ועמוד אחד של תוצאות.
 */
@Injectable()
export class RequestsStore {
  static readonly searchDebounceMs = 300;

  private readonly api = inject(RequestsApiService);

  private readonly query$ = new BehaviorSubject<RequestQuery>(DEFAULT_QUERY);
  private readonly searchTerms$ = new Subject<string>();
  private readonly refreshList$ = new Subject<void>();
  private readonly refreshSummary$ = new BehaviorSubject<void>(undefined);

  readonly query: Signal<RequestQuery> = toSignal(this.query$, { requireSync: true });

  readonly list: Signal<LoadState<PagedResult<ServiceRequest>>> = toSignal(
    merge(
      // אותה שאילתה פעמיים (למשל חיפוש שחזר לאותו טקסט) לא שולחת בקשה נוספת...
      this.query$.pipe(distinctUntilChanged(sameQuery)),
      // ...אבל רענון מפורש (אחרי עדכון / "נסה שוב") כן.
      this.refreshList$.pipe(map(() => this.query$.value)),
    ).pipe(switchMapToLoadState((query) => this.api.getPage(query))),
    { initialValue: initialLoadState<PagedResult<ServiceRequest>>() },
  );

  readonly summary: Signal<LoadState<RequestsSummary>> = toSignal(
    this.refreshSummary$.pipe(switchMapToLoadState(() => this.api.getSummary())),
    { initialValue: initialLoadState<RequestsSummary>() },
  );

  /** נתוני עזר: אם נכשלו, המסך ממשיך לעבוד בלי רשימות הבחירה. */
  readonly filterOptions: Signal<FilterOptions> = toSignal(
    this.api.getFilterOptions().pipe(catchError(() => of<FilterOptions>({ organizations: [], assignees: [] }))),
    { initialValue: { organizations: [], assignees: [] } },
  );

  private readonly transitions = toSignal(
    this.api.getStatusTransitions().pipe(catchError(() => of([]))),
    { initialValue: [] },
  );

  /** סטטוס ⇒ הסטטוסים שמותר לעבור אליהם. הכללים מגיעים מהשרת ולא משוכפלים בלקוח. */
  readonly allowedTransitions = computed(() => {
    const map = new Map<RequestStatus, RequestStatus[]>();
    for (const t of this.transitions()) map.set(t.status, t.allowedNext);
    return map;
  });

  constructor() {
    this.searchTerms$
      .pipe(
        debounceTime(RequestsStore.searchDebounceMs), // בקשה רק אחרי 300ms בלי הקלדה
        // "abc" ⇒ "abcd" ⇒ "abc" בתוך החלון, או רווח בסוף = אין בקשה מיותרת.
        // הטקסט נשמר כפי שהוקלד (בלי Trim), כדי שהתיבה לא "תבלע" רווח באמצע הקלדה;
        // ה-Trim נעשה בשירות ה-API.
        distinctUntilChanged((a, b) => a.trim() === b.trim()),
        takeUntilDestroyed(),
      )
      .subscribe((search) => this.setFilters({ search }));
  }

  /** כל הקשה בתיבת החיפוש. הבקשה נשלחת רק אחרי Debounce. */
  search(term: string): void {
    this.searchTerms$.next(term);
  }

  /** שינוי סינון מחזיר לעמוד 1: העמוד הנוכחי כנראה כבר לא קיים בתוצאות החדשות. */
  setFilters(filters: Partial<RequestFilters>): void {
    this.patch({ ...filters, page: 1 });
  }

  resetFilters(): void {
    const { sortBy, sortDirection, pageSize } = this.query$.value;
    this.query$.next({ ...DEFAULT_QUERY, sortBy, sortDirection, pageSize });
  }

  /** לחיצה על אותה עמודה הופכת כיוון; עמודה חדשה מתחילה מהחדש לישן (תאריכים) או בסדר עולה (טקסט). */
  sortBy(field: SortField): void {
    const { sortBy, sortDirection } = this.query$.value;
    const direction =
      field === sortBy ? (sortDirection === 'asc' ? 'desc' : 'asc') : isDateField(field) ? 'desc' : 'asc';
    this.patch({ sortBy: field, sortDirection: direction, page: 1 });
  }

  goToPage(page: number): void {
    this.patch({ page });
  }

  setPageSize(pageSize: number): void {
    this.patch({ pageSize, page: 1 });
  }

  /** אחרי עדכון סטטוס: הרשימה והנתונים המסכמים השתנו. */
  refreshAfterUpdate(): void {
    this.refreshList$.next();
    this.refreshSummary$.next();
  }

  retryList(): void {
    this.refreshList$.next();
  }

  retrySummary(): void {
    this.refreshSummary$.next();
  }

  private patch(changes: Partial<RequestQuery>): void {
    this.query$.next({ ...this.query$.value, ...changes });
  }
}

function isDateField(field: SortField): boolean {
  return field === 'createdAt' || field === 'updatedAt';
}

function sameQuery(a: RequestQuery, b: RequestQuery): boolean {
  return JSON.stringify(a) === JSON.stringify(b);
}
