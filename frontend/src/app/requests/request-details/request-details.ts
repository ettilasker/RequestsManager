import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  computed,
  inject,
  input,
  linkedSignal,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { Subject, finalize, map, merge } from 'rxjs';
import { PRIORITY_LABELS, RequestStatus, STATUS_LABELS, ServiceRequest, StatusChange } from '../../core/api-models';
import { CurrentUserService } from '../../core/current-user.service';
import { asConflict, describeHttpError } from '../../core/http-error';
import { initialLoadState, switchMapToLoadState } from '../../core/load-state';
import { LocalDateTimePipe } from '../../core/local-date-time.pipe';
import { RequestsApiService } from '../../core/requests-api.service';

type Message = { kind: 'success' | 'error' | 'conflict'; text: string };

/**
 * פרטי פנייה, עדכון סטטוס והיסטוריית שינויים.
 *
 * Concurrency: העדכון נשלח עם ה-version שהמשתמש רואה. אם מישהו אחר עדכן בינתיים,
 * השרת מחזיר 409 עם המצב העדכני. הרכיב מציג את המצב החדש ומבקש מהמשתמש להחליט שוב,
 * ולא מנסה "לדרוס" אוטומטית. האכיפה עצמה נעשית בשרת וב-DB; ה-UI רק מציג אותה.
 */
@Component({
  selector: 'app-request-details',
  imports: [LocalDateTimePipe],
  templateUrl: './request-details.html',
  styleUrl: './request-details.css',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RequestDetails {
  private readonly api = inject(RequestsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly currentUser = inject(CurrentUserService);

  readonly request = input.required<ServiceRequest>();
  readonly allowedTransitions = input.required<ReadonlyMap<RequestStatus, RequestStatus[]>>();

  /** הפנייה השתנתה: אחרי עדכון מוצלח, או אחרי 409 (המצב העדכני מהשרת). */
  readonly changed = output<ServiceRequest>();
  readonly closed = output<void>();

  protected readonly statusLabels = STATUS_LABELS;
  protected readonly priorityLabels = PRIORITY_LABELS;

  protected readonly nextStatuses = computed(() => this.allowedTransitions().get(this.request().status) ?? []);

  /** הבחירה מתאפסת בכל פעם שהפנייה (או הגרסה שלה) מתחלפת. */
  protected readonly selectedStatus = linkedSignal<ServiceRequest, RequestStatus | ''>({
    source: this.request,
    computation: () => '',
  });

  /**
   * מזהה הפנייה כ-computed: מודיע על שינוי רק כשהמזהה באמת משתנה, ולא כשמגיע אובייקט חדש
   * של אותה פנייה (למשל אחרי עדכון). בלי זה, ההודעה "עודכן בהצלחה" או הודעת ה-409
   * הייתה נמחקת מיד, כי ה-input מקבל אובייקט חדש.
   */
  private readonly requestId = computed(() => this.request().id);

  /** ההודעה נשמרת כשאותה פנייה מתעדכנת, ומתאפסת כשעוברים לפנייה אחרת. */
  protected readonly message = linkedSignal<number, Message | null>({
    source: this.requestId,
    computation: () => null,
  });

  protected readonly saving = signal(false);

  private readonly refreshHistory$ = new Subject<void>();
  private readonly requestId$ = toObservable(this.requestId);

  protected readonly history = toSignal(
    merge(this.requestId$, this.refreshHistory$.pipe(map(() => this.request().id))).pipe(
      switchMapToLoadState((id) => this.api.getHistory(id)),
    ),
    { initialValue: initialLoadState<StatusChange[]>() },
  );

  protected onStatusSelected(event: Event): void {
    this.selectedStatus.set((event.target as HTMLSelectElement).value as RequestStatus | '');
  }

  protected save(): void {
    const newStatus = this.selectedStatus();
    const changedBy = this.currentUser.name();
    if (!newStatus || !changedBy || this.saving()) return;

    const { id, version } = this.request();
    this.saving.set(true);
    this.message.set(null);

    this.api
      .updateStatus(id, newStatus, version, changedBy)
      .pipe(
        finalize(() => this.saving.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: (updated) => {
          this.changed.emit(updated);
          this.message.set({ kind: 'success', text: `הסטטוס עודכן ל"${STATUS_LABELS[updated.status]}".` });
          this.refreshHistory$.next();
        },
        error: (error: unknown) => this.handleError(error),
      });
  }

  private handleError(error: unknown): void {
    const conflict = asConflict(error);
    if (!conflict) {
      this.message.set({ kind: 'error', text: describeHttpError(error) });
      return;
    }

    if (conflict.current) {
      // מציגים למשתמש את המצב האמיתי, והוא מחליט מחדש. לא דורסים את השינוי של המשתמש האחר.
      this.changed.emit(conflict.current);
      this.refreshHistory$.next();
    }
    this.message.set({
      kind: 'conflict',
      text: conflict.current
        ? `הפנייה עודכנה בינתיים על ידי משתמש אחר, והסטטוס שלה כעת "${STATUS_LABELS[conflict.current.status]}". ` +
          'הנתונים במסך רועננו. בדקו את המצב ובחרו שוב אם עדיין נדרש שינוי.'
        : 'הפנייה עודכנה בינתיים על ידי משתמש אחר. רעננו ונסו שוב.',
    });
  }
}
