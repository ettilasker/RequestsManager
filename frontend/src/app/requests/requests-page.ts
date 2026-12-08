import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ServiceRequest } from '../core/api-models';
import { CurrentUserService } from '../core/current-user.service';
import { Paginator } from './paginator/paginator';
import { RequestDetails } from './request-details/request-details';
import { RequestFiltersPanel } from './request-filters/request-filters';
import { RequestsTable } from './requests-table/requests-table';
import { RequestsStore } from './requests.store';
import { SummaryPanel } from './summary-panel/summary-panel';

/**
 * מסך הפניות (Container): מחבר בין ה-Store לרכיבי התצוגה.
 * הרכיבים עצמם לא מכירים את ה-API: הם מקבלים נתונים (input) ומדווחים על פעולות (output).
 */
@Component({
  selector: 'app-requests-page',
  imports: [SummaryPanel, RequestFiltersPanel, RequestsTable, Paginator, RequestDetails],
  providers: [RequestsStore],
  templateUrl: './requests-page.html',
  styleUrl: './requests-page.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestsPage {
  protected readonly store = inject(RequestsStore);
  protected readonly currentUser = inject(CurrentUserService);

  protected readonly selected = signal<ServiceRequest | null>(null);

  protected onRequestChanged(request: ServiceRequest): void {
    this.selected.set(request);
    this.store.refreshAfterUpdate();
  }

  protected onCurrentUserSelected(event: Event): void {
    this.currentUser.set((event.target as HTMLSelectElement).value);
  }
}
