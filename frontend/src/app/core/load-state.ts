import { Observable, OperatorFunction, catchError, map, of, scan, startWith, switchMap } from 'rxjs';
import { describeHttpError } from './http-error';

/** מצב טעינה אחיד לכל נתון שמגיע מהשרת: Loading / נתונים / שגיאה. */
export interface LoadState<T> {
  loading: boolean;
  data: T | null;
  error: string | null;
}

export const initialLoadState = <T>(): LoadState<T> => ({ loading: true, data: null, error: null });

/**
 * הופך זרם של "טריגרים" (שאילתה, רענון) לזרם של LoadState.
 *
 * - switchMap: טריגר חדש מבטל את הבקשה הקודמת. HttpClient מבצע abort לבקשת ה-HTTP,
 *   כך שתשובה ישנה שמגיעה באיחור לעולם לא דורסת תוצאה חדשה (Race בחיפוש מהיר).
 * - startWith: מיד עם הטריגר, loading = true.
 * - scan: הנתונים הקודמים נשמרים בזמן טעינה, כדי שהטבלה לא "תקפוץ" לריקה בין עמודים.
 * - catchError בתוך ה-switchMap: שגיאה בבקשה אחת לא מסיימת את הזרם, והבקשה הבאה עובדת כרגיל.
 */
export function switchMapToLoadState<TTrigger, T>(
  load: (trigger: TTrigger) => Observable<T>,
): OperatorFunction<TTrigger, LoadState<T>> {
  return (source) =>
    source.pipe(
      switchMap((trigger) =>
        load(trigger).pipe(
          map((data): Partial<LoadState<T>> => ({ loading: false, data, error: null })),
          catchError((error: unknown) => of<Partial<LoadState<T>>>({ loading: false, error: describeHttpError(error) })),
          startWith<Partial<LoadState<T>>>({ loading: true, error: null }),
        ),
      ),
      scan((state: LoadState<T>, change: Partial<LoadState<T>>) => ({ ...state, ...change }), initialLoadState<T>()),
    );
}
