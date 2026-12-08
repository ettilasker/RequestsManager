import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { PAGE_SIZES } from '../../core/api-models';

/** דפדוף בצד השרת: הרכיב מקבל את מספר העמוד ואת הסה"כ מהשרת, ומדווח על מעבר עמוד. */
@Component({
  selector: 'app-paginator',
  templateUrl: './paginator.html',
  styleUrl: './paginator.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Paginator {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly totalPages = input.required<number>();
  readonly disabled = input(false);

  readonly pageChange = output<number>();
  readonly pageSizeChange = output<number>();

  protected readonly pageSizes = PAGE_SIZES;

  protected pageSizeOf(event: Event): number {
    return Number((event.target as HTMLSelectElement).value);
  }
}
