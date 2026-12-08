import { Injectable, signal } from '@angular/core';

/**
 * המשתמש הנוכחי (נשמר ב-ChangedBy של ההיסטוריה). אין במערכת הזדהות,
 * ולכן המשתמש בוחר את שמו מרשימה, והבחירה נשמרת בדפדפן.
 * במערכת אמיתית: נלקח מה-Token של המשתמש המחובר.
 */
@Injectable({ providedIn: 'root' })
export class CurrentUserService {
  private static readonly storageKey = 'requests-ui.current-user';

  readonly name = signal(localStorage.getItem(CurrentUserService.storageKey) ?? '');

  set(name: string): void {
    this.name.set(name);
    localStorage.setItem(CurrentUserService.storageKey, name);
  }
}
