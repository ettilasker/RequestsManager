import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PRIORITY_LABELS, RequestQuery, STATUS_LABELS, ServiceRequest, SortField } from '../../core/api-models';
import { LocalDateTimePipe } from '../../core/local-date-time.pipe';

interface Column {
  field: SortField | null;
  label: string;
}

/** טבלת הפניות. המיון מתבצע בשרת; הרכיב רק מדווח על לחיצה על כותרת. */
@Component({
  selector: 'app-requests-table',
  imports: [LocalDateTimePipe],
  templateUrl: './requests-table.html',
  styleUrl: './requests-table.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestsTable {
  readonly items = input.required<ServiceRequest[]>();
  readonly query = input.required<RequestQuery>();
  readonly selectedId = input<number | null>(null);
  readonly loading = input(false);

  readonly sort = output<SortField>();
  readonly select = output<ServiceRequest>();

  protected readonly statusLabels = STATUS_LABELS;
  protected readonly priorityLabels = PRIORITY_LABELS;

  protected readonly columns: Column[] = [
    { field: null, label: 'מס׳' },
    { field: 'title', label: 'כותרת' },
    { field: 'organizationName', label: 'ארגון' },
    { field: 'status', label: 'סטטוס' },
    { field: 'priority', label: 'עדיפות' },
    { field: null, label: 'מטפל' },
    { field: 'createdAt', label: 'נוצרה' },
    { field: 'updatedAt', label: 'עודכנה' },
  ];

  /** ערך aria-sort לקוראי מסך. */
  protected ariaSort(field: SortField | null): 'ascending' | 'descending' | null {
    if (!field || this.query().sortBy !== field) return null;
    return this.query().sortDirection === 'asc' ? 'ascending' : 'descending';
  }
}
