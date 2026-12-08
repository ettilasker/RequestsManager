import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './api-models';

/** מתרגם שגיאת HTTP (ProblemDetails מהשרת) להודעה ברורה למשתמש. */
export function describeHttpError(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) {
    return 'אירעה שגיאה לא צפויה.';
  }

  const problem = (error.error ?? null) as ProblemDetails | null;

  if (error.status === 0) {
    return 'לא ניתן להתחבר לשרת. ודאו שה-API פועל.';
  }
  if (error.status === 400 && problem?.errors) {
    return `נתונים לא תקינים: ${Object.values(problem.errors).flat().join(' ')}`;
  }
  if (error.status === 404) {
    return 'הפנייה לא נמצאה. ייתכן שנמחקה.';
  }
  if (error.status >= 500) {
    return `שגיאה בשרת. מזהה לדיווח: ${problem?.traceId ?? 'לא ידוע'}`;
  }
  return problem?.detail ?? problem?.title ?? `הבקשה נכשלה (${error.status}).`;
}

/** תשובת 409 מהשרת, כולל המצב העדכני של הפנייה (אם קיים). */
export function asConflict(error: unknown): ProblemDetails | null {
  return error instanceof HttpErrorResponse && error.status === 409 ? ((error.error ?? {}) as ProblemDetails) : null;
}
