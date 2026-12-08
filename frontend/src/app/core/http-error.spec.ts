import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { asConflict, describeHttpError } from './http-error';

describe('describeHttpError', () => {
  it('explains that the server is unreachable (status 0)', () => {
    expect(describeHttpError(new HttpErrorResponse({ status: 0 }))).toContain('לא ניתן להתחבר לשרת');
  });

  it('lists the validation messages of a 400 ProblemDetails', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { errors: { PageSize: ['The field PageSize must be between 1 and 100.'] } },
    });

    expect(describeHttpError(error)).toContain('PageSize must be between 1 and 100');
  });

  it('includes the traceId of a server error, for reporting', () => {
    expect(describeHttpError(new HttpErrorResponse({ status: 500, error: { traceId: 'abc' } }))).toContain('abc');
  });
});

describe('asConflict', () => {
  it('returns the ProblemDetails (with the current state) only for 409', () => {
    const current = { id: 1, status: 'Waiting', version: 3 };

    expect(asConflict(new HttpErrorResponse({ status: 409, error: { current } }))?.current).toEqual(current);
    expect(asConflict(new HttpErrorResponse({ status: 400 }))).toBeNull();
  });
});
