/**
 * טיפוסי החוזה מול ה-API (משקפים את ה-DTOs בצד השרת).
 * Enums מועברים כמחרוזות ("InProgress"), כפי שהשרת מחזיר אותם.
 */

export const REQUEST_STATUSES = ['New', 'InProgress', 'Waiting', 'Completed'] as const;
export type RequestStatus = (typeof REQUEST_STATUSES)[number];

export const REQUEST_PRIORITIES = ['Low', 'Medium', 'High'] as const;
export type RequestPriority = (typeof REQUEST_PRIORITIES)[number];

export const STATUS_LABELS: Record<RequestStatus, string> = {
  New: 'חדשה',
  InProgress: 'בטיפול',
  Waiting: 'ממתינה',
  Completed: 'הושלמה',
};

export const PRIORITY_LABELS: Record<RequestPriority, string> = {
  Low: 'נמוכה',
  Medium: 'בינונית',
  High: 'גבוהה',
};

export interface ServiceRequest {
  id: number;
  title: string;
  organizationName: string;
  status: RequestStatus;
  priority: RequestPriority;
  assignedTo: string | null;
  createdAt: string;
  updatedAt: string;
  version: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export type SortField = 'createdAt' | 'updatedAt' | 'priority' | 'status' | 'title' | 'organizationName';
export type SortDirection = 'asc' | 'desc';

/** מצב השליפה ב-UI. ריק ('' / []) = ללא סינון. */
export interface RequestQuery {
  page: number;
  pageSize: number;
  search: string;
  status: RequestStatus[];
  priority: RequestPriority[];
  organizationName: string;
  assignedTo: string;
  /** 'yyyy-MM-dd' לפי שעון מקומי, כפי ש-input[type=date] מחזיר. כולל. */
  createdFrom: string;
  /** 'yyyy-MM-dd' לפי שעון מקומי. כולל (ההמרה לטווח חצי-פתוח נעשית בשירות ה-API). */
  createdTo: string;
  sortBy: SortField;
  sortDirection: SortDirection;
}

export type RequestFilters = Pick<
  RequestQuery,
  'search' | 'status' | 'priority' | 'organizationName' | 'assignedTo' | 'createdFrom' | 'createdTo'
>;

export const PAGE_SIZES = [10, 20, 50, 100] as const;

export const DEFAULT_QUERY: RequestQuery = {
  page: 1,
  pageSize: 20,
  search: '',
  status: [],
  priority: [],
  organizationName: '',
  assignedTo: '',
  createdFrom: '',
  createdTo: '',
  sortBy: 'createdAt',
  sortDirection: 'desc',
};

export interface RequestsSummary {
  totalCount: number;
  openCount: number;
  byStatus: { status: RequestStatus; count: number }[];
  byPriority: { priority: RequestPriority; count: number }[];
  generatedAt: string;
}

export interface StatusChange {
  id: number;
  previousStatus: RequestStatus;
  newStatus: RequestStatus;
  changedAt: string;
  changedBy: string;
}

export interface StatusTransition {
  status: RequestStatus;
  allowedNext: RequestStatus[];
}

export interface FilterOptions {
  organizations: string[];
  assignees: string[];
}

/** RFC 9457 – גוף תשובת שגיאה מהשרת. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  traceId?: string;
  errors?: Record<string, string[]>;
  /** בתשובת 409: המצב העדכני של הפנייה. */
  current?: ServiceRequest;
}
