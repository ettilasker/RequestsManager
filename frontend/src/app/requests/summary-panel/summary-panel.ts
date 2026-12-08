import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PRIORITY_LABELS, RequestsSummary, STATUS_LABELS } from '../../core/api-models';
import { LoadState } from '../../core/load-state';
import { LocalDateTimePipe } from '../../core/local-date-time.pipe';

/** הצגת הנתונים המסכמים (Aggregations). רכיב תצוגה בלבד. */
@Component({
  selector: 'app-summary-panel',
  imports: [LocalDateTimePipe],
  templateUrl: './summary-panel.html',
  styleUrl: './summary-panel.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SummaryPanel {
  readonly state = input.required<LoadState<RequestsSummary>>();
  readonly retry = output<void>();

  protected readonly statusLabels = STATUS_LABELS;
  protected readonly priorityLabels = PRIORITY_LABELS;
}
