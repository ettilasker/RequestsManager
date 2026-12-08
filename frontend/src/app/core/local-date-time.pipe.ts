import { Pipe, PipeTransform } from '@angular/core';

const formatter = new Intl.DateTimeFormat('he-IL', { dateStyle: 'short', timeStyle: 'short' });

/** תאריך UTC מהשרת ⇒ תצוגה לפי שעון ואזור הזמן של המשתמש. */
@Pipe({ name: 'localDateTime' })
export class LocalDateTimePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    return value ? formatter.format(new Date(value)) : '';
  }
}
