# מערכת לניהול פניות – מבדק Full Stack

מערכת לניהול פניות ובקשות שמגיעות מארגונים וממעסיקים. היא כוללת REST API ב-.NET 10 ולקוח Angular 22, על 100,000 רשומות בדיקה. המערכת מאפשרת חיפוש, סינון, מיון ודפדוף בצד השרת, עדכון סטטוס עם הגנה מעדכונים מתחרים, היסטוריית שינויים, עדכון Bulk ונתונים מסכמים.

## מפת ההגשה: איפה כל סעיף במבדק

| סעיף במבדק | איפה |
|---|---|
| מבנה פנייה ו-100,000 רשומות | [Domain/](backend/RequestsManager.Api/Domain/), [Data/Seeding/](backend/RequestsManager.Api/Data/Seeding/) · [בסיס נתונים](#בסיס-נתונים-ואינדקסים) |
| 1. שליפת נתונים | [RequestQueryService.cs](backend/RequestsManager.Api/Services/RequestQueryService.cs) · [API](#api) · [PERFORMANCE.md › 1](docs/PERFORMANCE.md) |
| 2. עדכון סטטוס ותחרותיות | [RequestStatusService.cs](backend/RequestsManager.Api/Services/RequestStatusService.cs) · [Concurrency](#concurrency-ועדכון-bulk) · [DECISIONS.md › D3, D8](docs/DECISIONS.md) |
| 3. היסטוריית שינויים | [ServiceRequest.ChangeStatus](backend/RequestsManager.Api/Domain/ServiceRequest.cs) · `GET /api/requests/{id}/history` |
| 4. פעולת Bulk | [Concurrency ו-Bulk](#concurrency-ועדכון-bulk) · [DECISIONS.md › D9](docs/DECISIONS.md) |
| 5. Angular | [frontend/src/app/](frontend/src/app/) · [ממשק Angular](#ממשק-angular) · [DECISIONS.md › D13](docs/DECISIONS.md) |
| 6. ביצועים | **[docs/PERFORMANCE.md](docs/PERFORMANCE.md)** · [docs/perf-results.md](docs/perf-results.md) (Query Plans) |
| 7. Cache | [SummaryCache.cs](backend/RequestsManager.Api/Caching/SummaryCache.cs) · [Cache](#cache-ו-invalidation) · [DECISIONS.md › D11](docs/DECISIONS.md) |
| 8. בדיקות אוטומטיות | [backend/RequestsManager.Tests/](backend/RequestsManager.Tests/), ‏`*.spec.ts` · [בדיקות](#בדיקות-אוטומטיות) |
| 9. תכנון עבודה | **[docs/WORK_PLAN.md](docs/WORK_PLAN.md)** |
| 10. איכות קוד | [AGENTS.md](AGENTS.md) (מוסכמות) · [מבנה הפתרון](#מבנה-הפתרון) |
| 11. תיעוד | המסמך הזה · [docs/DECISIONS.md](docs/DECISIONS.md) |

---

## הרצה

**דרישות:** ‏[.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0) ו-[Node.js](https://nodejs.org/) 22 ומעלה (נבדק עם Node 24). **לא צריך להתקין בסיס נתונים:** ה-DB הוא קובץ SQLite שנוצר אוטומטית בהרצה הראשונה, יחד עם 100,000 רשומות בדיקה (כ-2 שניות).

**1. השרת** (טרמינל ראשון, מתיקיית השורש):

```bash
dotnet run --project backend/RequestsManager.Api
# API:           http://localhost:5202
# תיעוד API:     http://localhost:5202/scalar   (אינטראקטיבי)
```

**2. הממשק** (טרמינל שני):

```bash
cd frontend
npm install
npm start
# ממשק:  http://localhost:4300
```

הממשק מעביר את בקשות `/api` לשרת דרך Proxy (`frontend/proxy.conf.json`), ולכן אין צורך בהגדרות CORS.

**בממשק:** בחרו "משתמש נוכחי" בראש המסך כדי לעדכן סטטוס. **כדי לראות 409 Conflict:** פתחו את אותה פנייה בשתי לשוניות, עדכנו בראשונה ואז נסו לעדכן בשנייה.

**פקודות נוספות:**

```bash
dotnet run --project backend/RequestsManager.Api -- --reseed      # יצירה מחדש של נתוני הבדיקה (דטרמיניסטי)
dotnet test                                                       # בדיקות Backend
cd frontend && npx ng test --watch=false                          # בדיקות Frontend
dotnet run -c Release --project tools/RequestsManager.PerfReport  # מדידת ביצועים (מייצר docs/perf-results.md)
```

בקשות API לדוגמה: [RequestsManager.Api.http](backend/RequestsManager.Api/RequestsManager.Api.http)

---

## טכנולוגיות וגרסאות

| רכיב | טכנולוגיה | גרסה |
|---|---|---|
| Backend | ASP.NET Core Web API (Controllers) | .NET 10 (LTS) |
| ORM | Entity Framework Core | 10.0 |
| בסיס נתונים | SQLite (מצב WAL) | 3.53 (Microsoft.Data.Sqlite 10.0) |
| תיעוד API | OpenAPI + Scalar | – |
| בדיקות Backend | xUnit, ‏WebApplicationFactory | 2.9 / 10.0 |
| Frontend | Angular (Standalone, ‏Signals, ‏Zoneless), ‏RxJS, ‏TypeScript | 22.3 / 7.8 / 6.0 |
| בדיקות Frontend | Vitest + jsdom | 5.1 |

---

## מבנה הפתרון

```
backend/RequestsManager.Api/
  Controllers/      HTTP בלבד: קלט ⇒ Service ⇒ קוד סטטוס
  Services/         RequestQueryService (שליפות), RequestStatusService (עדכון בודד ו-Bulk)
  Domain/           ServiceRequest (+ ChangeStatus), RequestStatusChange (Audit), StatusTransitions
  Dtos/             חוזי ה-API ו-Validation. ישויות DB לא יוצאות מה-API
  Data/             AppDbContext, Migrations (כולל אינדקסים), Seeding
  Caching/          SummaryCache: מפתח, TTL ו-Invalidation במקום אחד
  Infrastructure/   טיפול גלובלי בשגיאות (ProblemDetails)
backend/RequestsManager.Tests/
  Unit/             לוגיקה טהורה
  Integration/      API מלא מול SQLite אמיתי (WebApplicationFactory)
frontend/src/app/
  core/             טיפוסי החוזה, RequestsApiService, שגיאות, LoadState
  requests/         requests.store.ts (RxJS), requests-page (Container), רכיבי תצוגה
tools/RequestsManager.PerfReport/   מדידת ביצועים לשחזור: Query Plans ותזמונים, עם ובלי אינדקסים
docs/               תוכנית עבודה, החלטות, ביצועים
```

**עקרונות:** פרויקט API אחד עם הפרדה לתיקיות, בלי Over Engineering: אין Repository מעל EF, אין MediatR ואין AutoMapper ([DECISIONS.md › D2](docs/DECISIONS.md)). ‏DI עם Lifetimes מוגדרים (DbContext ו-Services הם Scoped, Cache הוא Singleton). כל I/O אסינכרוני עם `CancellationToken`. כל שגיאה מוחזרת כ-ProblemDetails עם `traceId`. ה-Logging כולל אירועים משמעותיים בלי תוכן הפניות.

---

## API

| Method | נתיב | תיאור | קודים |
|---|---|---|---|
| GET | `/api/requests` | רשימה: דפדוף, סינון משולב, חיפוש ומיון בצד השרת | 200, ‏400 |
| GET | `/api/requests/{id}` | פנייה בודדת | 200, ‏404 |
| GET | `/api/requests/summary` | נתונים מסכמים: כמות לפי סטטוס ולפי עדיפות (Cache) | 200 |
| GET | `/api/requests/filter-options` | שמות ארגונים ומטפלים, לרשימות הבחירה | 200 |
| GET | `/api/requests/status-transitions` | חוקי מעבר הסטטוס | 200 |
| PATCH | `/api/requests/{id}/status` | עדכון סטטוס, עם הגנה מעדכון מתחרה | 200, ‏400, ‏404, ‏409 |
| POST | `/api/requests/bulk-status` | עדכון סטטוס של עד 100 פניות (Partial Success) | 200, ‏400 |
| GET | `/api/requests/{id}/history` | היסטוריית שינויי סטטוס (Audit) | 200, ‏404 |

**פרמטרים של `/api/requests`:**
- `page`, ‏`pageSize` (ברירת מחדל 20, מקסימום 100)
- `status` ו-`priority` (אפשר כמה ערכים)
- `organizationName`, ‏`assignedTo` (התאמה מדויקת)
- `search` ("מכיל", בכותרת ובשם הארגון)
- `createdFrom` / `createdTo` (טווח `[from, to)`)
- `sortBy` (`createdAt` / `updatedAt` / `priority` / `status` / `title` / `organizationName`) ו-`sortDirection` (`asc` / `desc`)

פירוט ונימוקים: [DECISIONS.md › D6](docs/DECISIONS.md).

---

## בסיס נתונים ואינדקסים

**SQLite**, כדי שהבודקים יוכלו להריץ בלי שום התקנה. יש בו אינדקסים, טרנזקציות ו-`EXPLAIN QUERY PLAN`. המעבר ל-SQL Server הוא החלפת Provider ב-EF Core ([DECISIONS.md › D1](docs/DECISIONS.md)).

**שתי טבלאות:** `Requests` (הפניות, עם `Version` כ-Concurrency Token) ו-`RequestStatusChanges` (Audit, עם אינדקס `(RequestId, ChangedAt)`).

**אינדקסים** (נבחרו לפי מדידה, לפני ואחרי):

| אינדקס | תרחיש | שיפור |
|---|---|---|
| `(CreatedAt)` | מיון ברירת המחדל, טווח תאריכים, עמודים עמוקים | פי 10 עד 21 |
| `(Status, Priority, CreatedAt)` | סינון סטטוס ועדיפות, ‏GROUP BY של הנתונים המסכמים | פי 5 עד 26 |
| `(AssignedTo, CreatedAt)` | "הפניות של מטפל X בתקופה Y" | פי 40 |
| `(OrganizationName)` | סינון ומיון לפי ארגון, ‏DISTINCT לרשימת הבחירה | פי 5 עד 35 |

המחיר: כ-0.4ms לכל עדכון סטטוס. ניתוח מלא, אינדקסים שנשקלו ונדחו, וצווארי בקבוק: **[docs/PERFORMANCE.md](docs/PERFORMANCE.md)**.

---

## Concurrency ועדכון Bulk

**Optimistic Concurrency, שנאכף ב-DB:** לכל פנייה יש `version`. הלקוח שולח את ה-version שראה, והעדכון מתבצע כ-`UPDATE ... WHERE Id = @id AND Version = @version`. אם מישהו עדכן בינתיים, אף שורה לא מתעדכנת והתשובה היא **409 Conflict**, יחד עם המצב העדכני של הפנייה. כל עדכון מעלה את `version` ב-1 ומעדכן את `updatedAt`, ורשומת ההיסטוריה נשמרת **באותה טרנזקציה** (`ServiceRequest.ChangeStatus` הוא המקום היחיד שמשנה סטטוס).

**סדר הבדיקות:** קלט לא תקין (400), פנייה לא קיימת (404), גרסה לא עדכנית (409), מעבר אסור (400). חוקי המעבר: ‏New ⇒ InProgress ⇒ Waiting / Completed, ‏Waiting ⇒ InProgress / Completed. ‏Completed הוא סטטוס סופי ([DECISIONS.md › D8](docs/DECISIONS.md)).

> **נבדק בפועל:** 10 בקשות מקבילות עם אותו version הניבו בדיוק 200 אחד ותשע תשובות 409, ורשומת היסטוריה אחת. בלוג השרת נראה שחלק מהבקשות עברו את בדיקת הגרסה בקוד ונעצרו בתנאי `WHERE Version` ב-DB. ההגנה נאכפת ב-DB ולא רק בקוד. התרחיש מכוסה גם בבדיקה אוטומטית.

**Bulk (עד 100 פניות): Partial Success.** כל פנייה מקבלת תוצאה משלה (`Updated` / `NotFound` / `Conflict` / `InvalidTransition`), וכל העדכונים התקינים נשמרים **בטרנזקציה אחת**. אם פנייה משתנה בין הטעינה לשמירה, השמירה מבוטלת, הנתונים נטענים מחדש, ויש ניסיון נוסף (עד 3). כך אותה פנייה מסומנת Conflict והשאר נשמרות. **הנימוק:** כל פנייה היא יחידה עסקית עצמאית, ופנייה אחת שמישהו אחר שינה לא צריכה לבטל 99 עדכונים תקינים ([DECISIONS.md › D9](docs/DECISIONS.md)).

```json
POST /api/requests/bulk-status
{ "newStatus": "Completed", "changedBy": "דנה כהן",
  "items": [ { "id": 17, "version": 3 }, { "id": 42, "version": 1 } ] }

→ 200 { "requested": 2, "updated": 1, "failed": 1,
        "results": [ { "id": 17, "outcome": "Updated", ... },
                     { "id": 42, "outcome": "Conflict", "message": "...", "request": { ...current... } } ] }
```

---

## Cache ו-Invalidation

- **מה:** הנתונים המסכמים (`/summary`). הם נקראים בכל טעינת מסך על ידי כל המשתמשים, זהים לכולם, ודורשים סריקה של כל הטבלה. רשימת הפניות **לא** נשמרת ב-Cache, כי כמעט כל צירוף סינון הוא ייחודי.
- **Expiration:** ‏60 שניות (Absolute), כרשת ביטחון.
- **Invalidation:** מיד אחרי כל שינוי סטטוס מוצלח (בודד או Bulk), אחרי ה-Commit. מפתח ה-Cache כולל מונה "דור" שעולה בכל ניקוי, וכך חישוב שהתחיל לפני עדכון והסתיים אחריו לא יכול לשמור ערך ישן.
- **כמה מופעי שרת:** ‏`IMemoryCache` הוא מקומי לכל שרת. בסביבה כזו צריך Redis משותף, או Cache מקומי עם ניקוי דרך Redis Pub/Sub.

פירוט: [DECISIONS.md › D11](docs/DECISIONS.md).

---

## ממשק Angular

- **חיפוש, סינון, מיון ודפדוף בצד השרת.** הלקוח מחזיק רק את פרמטרי השאילתה ועמוד אחד של תוצאות.
- **Debounce** של 300ms לחיפוש, ו-**`switchMap`** שמבטל את הבקשה הקודמת (abort) כשהחיפוש משתנה מהר, כך שתשובה ישנה לעולם לא דורסת חדשה.
- **מצבי Loading / Empty / Error**, כולל "נסו שוב". בזמן טעינה הנתונים הקודמים נשארים, מעומעמים.
- **עדכון סטטוס:** מוצגים רק מעברים מותרים (מהשרת). ב-**409** מוצג המצב העדכני עם הסבר, והמשתמש מחליט מחדש. אין ניסיון חוזר אוטומטי שידרוס את השינוי של המשתמש האחר.
- **נתונים מסכמים** והיסטוריית שינויים לכל פנייה.
- **הפרדת אחריות:** כל ה-RxJS נמצא ב-`RequestsStore`. רכיבי התצוגה מקבלים `input` ומדווחים ב-`output`, ולא מכירים את ה-API.

מבנה ונימוקים: [DECISIONS.md › D13](docs/DECISIONS.md).

---

## בדיקות אוטומטיות

**65 בדיקות:** ‏48 ב-Backend (בערך 4 שניות) ו-17 ב-Frontend. בלי דרישות מוקדמות: כל בדיקת Integration יוצרת קובץ SQLite זמני משלה.

| קובץ | סוג | מה נבדק |
|---|---|---|
| `StatusTransitionsTests` | Unit | טבלת המעברים המותרים |
| `ServiceRequestTests` | Unit | שינוי סטטוס מעדכן Status, ‏Version ו-UpdatedAt יחד ומחזיר Audit; מעבר אסור לא משנה דבר |
| `RequestListQueryValidationTests` | Unit | גבולות דפדוף, אורך חיפוש, טווח תאריכים |
| `SummaryCacheTests` | Unit | פגיעה ב-Cache, ‏Invalidation, ומניעת ה-Race שבין חישוב לניקוי |
| `RequestsQueryApiTests` | **Integration** | סינון משולב ומיון (מאומתים מול ה-DB), חיפוש, Escape ל-`%`, דפדוף יציב, ערכי סינון, ‏400 לכל פרמטר לא תקין, ‏404 |
| `StatusUpdateApiTests` | **Integration** | עדכון תקין והיסטוריה, **‏409 על Version ישן בלי Lost Update**, **‏10 בקשות מקבילות: בדיוק אחת מצליחה**, מעבר אסור, שדה חסר, ‏404 |
| `BulkUpdateApiTests` | **Integration** | ‏Partial Success עם כל סוגי הכישלון ואימות ב-DB; מעל 100 פניות; מזהים כפולים |
| `SummaryCacheApiTests` | **Integration** | הנתון מוגש מה-Cache ומתעדכן מיד אחרי שינוי סטטוס |
| `requests.store.spec.ts` | Frontend | ‏Debounce, ביטול בקשה קודמת (`switchMap`), שמירת נתונים בזמן טעינה, חזרה לעמוד 1, שגיאה וניסיון חוזר |
| `requests-page.spec.ts` | Frontend (רכיב) | המסך ב-DOM: טבלה וסיכום, מצב ריק, מצב שגיאה, **תרחיש 409**, חסימת עדכון בלי משתמש |
| `http-error.spec.ts` | Frontend | תרגום שגיאות שרת להודעות למשתמש |

**וידוא שהבדיקות בודקות משהו:** הקוד נשבר בכוונה (הסרת ה-Escape, הסרת ה-Cache Invalidation, החלפת `switchMap` ב-`mergeMap`, הסרת ה-Debounce), ובכל פעם נכשלו בדיוק הבדיקות הרלוונטיות. אסטרטגיה ונימוקים: [DECISIONS.md › D12](docs/DECISIONS.md).

---

## החלטות טכנולוגיות מרכזיות

**1. SQLite ולא SQL Server** ([D1](docs/DECISIONS.md)): כדי להריץ בלי שום התקנה. *חלופות:* SQL Server, שמתאים יותר לייצור (‏`rowversion`, ‏Full-Text) אבל דורש התקנה או Docker, ו-MongoDB, שאינו מתאים לנתונים יחסיים שדורשים טרנזקציה של עדכון ו-Audit. *המחיר:* כותב אחד בכל רגע.

**2. פרויקט API אחד עם תיקיות, ולא Clean Architecture** ([D2](docs/DECISIONS.md)): למערכת עם שתי ישויות, ארבעה פרויקטים וממשקים עם מימוש יחיד הם מורכבות בלי תועלת. *חלופה:* הפרדה לפרויקטים Api, Application, Domain ו-Infrastructure. *המחיר:* ההפרדה נשמרת במוסכמות ולא נאכפת על ידי הקומפיילר.

עוד 11 החלטות מתועדות (Concurrency, ‏Bulk, ‏Cache, בדיקות, Angular ועוד): [docs/DECISIONS.md](docs/DECISIONS.md).

---

## מגבלה ידועה ושיפור אפשרי

**מגבלה ידועה: חיפוש טקסט חופשי סורק את כל הטבלה.** `LIKE '%x%'` לא יכול להשתמש באינדקס. זה צוואר הבקבוק שנמדד: 46ms על 100,000 פניות, והזמן גדל ליניארית עם כמות הנתונים.

**שיפור אפשרי: אינדקס FTS5 עם `tokenize='trigram'`.** הוא תומך בחיפוש תת-מחרוזת, גם בעברית, מאינדקס במקום סריקה. בנוסף: Keyset Pagination לעמודים עמוקים, ושימוש בספירה השמורה ב-Cache במקום `COUNT` בכל עמוד ([PERFORMANCE.md › 6](docs/PERFORMANCE.md)).

---

## תכנון עבודה

**[docs/WORK_PLAN.md](docs/WORK_PLAN.md):** ‏10 Features ו-39 משימות, כל אחת עם תוצר מצופה, הערכת מאמץ ותלויות. המסמך כולל גרף תלויות, סדר ביצוע בשישה שלבים, מיפוי של כל סעיף במבדק למשימות, וסיכונים שזוהו מראש. משימות שנוספו תוך כדי עבודה מסומנות ככאלה.

---

## שימוש בכלי AI

**הכלי:** Claude Code (Anthropic) בתוך VS Code.

**אופן העבודה:**
- הגדרתי את דרישות הפרויקט, המגבלות וההחלטות המרכזיות, לרבות בחירה ב-SQLite לצורך הרצה ללא התקנות נוספות, הימנעות מ-Over Engineering וחלוקת העבודה לשישה שלבים בהתאם לתוכנית העבודה.
- נעזרתי ב-AI לתכנון ולמימוש הקוד ב-Backend וב-Frontend, לכתיבת בדיקות ולפיתוח כלי המדידה, וכן להכנת טיוטות לתיעוד.
- העבודה התבצעה באופן הדרגתי: הגדרת משימות, מימוש, בדיקה ואישור התוצאות בסוף כל שלב לפני המעבר לשלב הבא.

**בדיקות ובקרת איכות:**
- הרצתי את המערכת וביצעתי בדיקות ידניות בממשק, כולל חיפוש, סינון, מיון, דפדוף, עדכון סטטוס ובדיקת מנגנון מניעת עדכונים מקבילים (409) בשתי לשוניות.
- בדקתי את השרת באופן ישיר, כולל קלטים לא תקינים, 10 בקשות מקבילות ובחינת תקינות הבדיקות האוטומטיות באמצעות הכנסת כשלים מכוונת.
- בחנתי את התנהגות המערכת ואת תוצאות הבדיקות, זיהיתי בעיות וביקשתי תיקונים ושיפורים בהתאם לממצאים.

**ממצאים שתוקנו במהלך העבודה:**
- גלישה (Overflow) בחישוב הדפדוף.
- חשיפת שמות טיפוסים פנימיים בהודעות שגיאה.
- הודעה למשתמש שנעלמה מיד לאחר עדכון.
- רווח שנמחק בתיבת החיפוש.
- טענה לא מדויקת בתיעוד.


