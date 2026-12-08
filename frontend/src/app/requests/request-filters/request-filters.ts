import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import {
  FilterOptions,
  PRIORITY_LABELS,
  REQUEST_PRIORITIES,
  REQUEST_STATUSES,
  RequestFilters,
  RequestPriority,
  RequestQuery,
  RequestStatus,
  STATUS_LABELS,
} from '../../core/api-models';

/**
 * טופס הסינון. רכיב תצוגה: מקבל את השאילתה הנוכחית ומדווח על שינויים.
 * החיפוש החופשי מדווח על כל הקשה (searchChange) – ה-Debounce נעשה ב-Store.
 * שאר הסינונים מדווחים מיד (filtersChange).
 */
@Component({
  selector: 'app-request-filters',
  templateUrl: './request-filters.html',
  styleUrl: './request-filters.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestFiltersPanel {
  readonly query = input.required<RequestQuery>();
  readonly options = input.required<FilterOptions>();

  readonly searchChange = output<string>();
  readonly filtersChange = output<Partial<RequestFilters>>();
  readonly reset = output<void>();

  protected readonly statuses = REQUEST_STATUSES;
  protected readonly priorities = REQUEST_PRIORITIES;
  protected readonly statusLabels = STATUS_LABELS;
  protected readonly priorityLabels = PRIORITY_LABELS;

  protected toggleStatus(status: RequestStatus): void {
    this.filtersChange.emit({ status: toggle(this.query().status, status) });
  }

  protected togglePriority(priority: RequestPriority): void {
    this.filtersChange.emit({ priority: toggle(this.query().priority, priority) });
  }

  protected valueOf(event: Event): string {
    return (event.target as HTMLInputElement | HTMLSelectElement).value;
  }
}

function toggle<T>(values: T[], value: T): T[] {
  return values.includes(value) ? values.filter((v) => v !== value) : [...values, value];
}
