# הנחיות לסוכני AI (AGENTS.md)

הקובץ מיועד לסוכני AI (Claude Code, Copilot וכדומה) שעובדים על הפרויקט, ולמפתחים חדשים. הוא מרכז את המבנה, המוסכמות והפקודות.

## על הפרויקט

מערכת לניהול פניות מארגונים ומעסיקים, שנבנתה כמבדק Full Stack. היא כוללת API ב-.NET ולקוח Angular, על 100,000 רשומות.
- הדרישות מפורקות למשימות ב-[docs/WORK_PLAN.md](docs/WORK_PLAN.md). **זה מקור האמת לסטטוס העבודה.**
- ההחלטות הטכנולוגיות מתועדות ב-[docs/DECISIONS.md](docs/DECISIONS.md).

## מבנה

```
backend/RequestsManager.Api/
  Controllers/   ← HTTP בלבד: קבלת קלט, קריאה ל-Service, החזרת קוד סטטוס. בלי לוגיקה עסקית.
  Services/      ← לוגיקה עסקית ושאילתות.
  Domain/        ← ישויות, Enums וחוקי Domain (למשל מעברי סטטוס).
  Dtos/          ← חוזי ה-API (records). ישויות DB לא יוצאות מה-API.
  Data/          ← AppDbContext, ‏Migrations, ‏Seeding.
  Infrastructure/← רכיבים רוחביים (טיפול גלובלי בשגיאות).
  Caching/       ← SummaryCache: מפתח, TTL ו-Invalidation במקום אחד.
backend/RequestsManager.Tests/
  Unit/          ← לוגיקה טהורה, בלי DB ובלי HTTP.
  Integration/   ← ApiFactory (WebApplicationFactory + SQLite זמני). בדיקות שמשנות נתונים יוצרות Factory משלהן.
tools/RequestsManager.PerfReport/ ← מדידת ביצועים לשחזור (Query Plans + תזמונים, עם/בלי אינדקסים) ⇒ docs/perf-results.md
frontend/src/app/
  core/          ← טיפוסי החוזה, RequestsApiService, שגיאות, LoadState (בלי תלות במסך).
  requests/      ← requests.store.ts (כל זרמי ה-RxJS), requests-page (Container), רכיבי תצוגה.
docs/                            ← תוכנית עבודה, החלטות, ביצועים
```

## פקודות

```bash
dotnet build                                                   # בנייה (מתיקיית השורש)
dotnet run --project backend/RequestsManager.Api               # הרצת ה-API ‏(http://localhost:5202)
dotnet run --project backend/RequestsManager.Api -- --reseed   # יצירה מחדש של נתוני הבדיקה
dotnet test                                                    # כל הבדיקות
dotnet run -c Release --project tools/RequestsManager.PerfReport   # מדידת ביצועים ⇒ docs/perf-results.md
dotnet ef migrations add <Name> --project backend/RequestsManager.Api --output-dir Data/Migrations
```

```bash
cd frontend && npm install && npm start      # ממשק: http://localhost:4300 (Proxy ל-/api)
cd frontend && npx ng test --watch=false     # בדיקות Frontend (Vitest)
cd frontend && npx ng build                  # Build (strictTemplates)
```

- גרסת ה-SDK מוגדרת ב-`global.json` ‏(.NET 10). אם `dotnet --version` מחזיר גרסה ישנה יותר, יש להצביע על SDK 10 דרך `DOTNET_ROOT` ו-`PATH`.
- `dotnet-ef` מוגדר ככלי מקומי ב-`dotnet-tools.json`. בפעם הראשונה מריצים `dotnet tool restore`.
- קובץ ה-DB נוצר ב-`backend/RequestsManager.Api/App_Data/` (ב-.gitignore).

## מוסכמות קוד

- **שפה:** קוד, שמות ו-commits באנגלית. הערות בקוד ותיעוד בעברית.
- **שאילתות קריאה:** ‏`AsNoTracking()` והטלה ל-DTO ב-`Select`, כך ש-SQL שולף רק את העמודות הדרושות. אסור לטעון רשימה לזיכרון ואז לסנן, למיין או לדפדף.
- **Async:** כל פעולת I/O היא async ומקבלת `CancellationToken` עד ה-DB. אין `.Result` או `.Wait()`.
- **זמנים:** ‏UTC בלבד, דרך `TimeProvider` (מוזרק, כך שאפשר לבדוק אותו).
- **שגיאות:** ‏ProblemDetails ‏(RFC 9457) בכל תשובת שגיאה. Validation מחזיר 400, פנייה לא קיימת 404, התנגשות 409.
- **Concurrency:** ‏`ServiceRequest.Version` הוא Concurrency Token. כל עדכון מעלה אותו ב-1 ומעדכן את `UpdatedAt`, וכל שינוי סטטוס נכתב ל-`RequestStatusChanges` באותה `SaveChanges`.
- **Mapping:** ידני ב-DTO או ב-`Select`. בלי AutoMapper.
- **DI Lifetimes:** ‏DbContext ו-Services הם Scoped. רכיבים חסרי מצב ומטמון הם Singleton.
- **Logging:** מתעדים אירועים משמעותיים (Seed, עדכון, Conflict) עם Structured Logging. לא כותבים ללוג תוכן של פניות.

## מוסכמות Frontend

- **רכיבי תצוגה** מקבלים `input()` ומדווחים ב-`output()`, ולא מזריקים את `RequestsApiService`. גישה לשרת נעשית רק דרך ה-Store או `RequestDetails`.
- **RxJS לזרמים** (debounce, ‏switchMap), ו-**Signals למצב** שהתבנית מציגה (`toSignal`). בלי `subscribe` ידני, מלבד פעולה חד-פעמית עם `takeUntilDestroyed`.
- כל טעינה עוברת דרך `switchMapToLoadState`, שמספק Loading/Error אחידים וביטול בקשה קודמת.
- `ChangeDetectionStrategy.OnPush` בכל הרכיבים, ו-`strict` ו-`strictTemplates` פעילים.
- טקסט למשתמש בעברית (RTL), וזמנים מוצגים לפי שעון מקומי (`localDateTime`).

## עקרונות

- **אינדקס חדש = מדידה:** מוסיפים אינדקס רק אחרי הרצת כלי המדידה, ומעדכנים את docs/PERFORMANCE.md.
- **בלי Over-Engineering:** אין Repository מעל EF, אין MediatR, ואין פרויקטים נוספים בלי צורך מוכח. החלטה כזו נכנסת קודם ל-DECISIONS.md.
- **התיעוד משקף את הקוד:** כל שינוי התנהגות מעדכן את README/docs. משימה שהושלמה מסומנת ✅ ב-WORK_PLAN.md.
- **בסיום משימה:** ‏`dotnet build` בלי אזהרות (TreatWarningsAsErrors) ו-`dotnet test` ירוק.
- לא מבצעים commit או push בלי אישור מפורש של בעלת הפרויקט.
