<!-- נוצר אוטומטית ע"י tools/RequestsManager.PerfReport. אין לערוך ידנית. -->
# תוצאות מדידה (נוצר אוטומטית)

- רשומות: **100,000** (Seed 20261201) · הרצות לכל תרחיש: 3 חימום + **15** נמדדות (חציון)
- סביבה: Microsoft Windows NT 10.0.26100.0, ‏.NET 10.0.15, ‏SQLite 3.53.3, ‏16 ליבות
- הזמן כולל את כל מה שה-Service עושה: בניית השאילתה, הרצה ב-DB והמרה ל-DTO (בלי HTTP).

## השוואה

| # | תרחיש | קריאת API | בלי אינדקסים (ms) | עם אינדקסים (ms) | פי |
|---|---|---|---|---|---|
| S1 | רשימה – עמוד ראשון (ברירת מחדל) | `GET /api/requests` | 82.7 | 7.74 | 10.7× |
| S2 | סינון סטטוס + עדיפות | `?status=New&status=InProgress&priority=High` | 43.9 | 1.72 | 25.6× |
| S3 | סינון מטפל + טווח תאריכים | `?assignedTo=דנה כהן&createdFrom=2026-01-01&createdTo=2026-04-01` | 43.5 | 1.07 | 40.5× |
| S4 | סינון ארגון (התאמה מדויקת) | `?organizationName=כרמל תקשורת אגודה שיתופית` | 41.8 | 1.20 | 34.9× |
| S5 | חיפוש טקסט חופשי | `?search=ערעור` | 92.5 | 46.3 | 2.0× |
| S6 | מיון לפי שם ארגון | `?sortBy=organizationName&sortDirection=asc` | 37.8 | 7.89 | 4.8× |
| S7 | עמוד עמוק (OFFSET גדול) | `?page=900&pageSize=100` | 282.5 | 13.5 | 21.0× |
| S8 | נתונים מסכמים (בלי Cache) | `GET /api/requests/summary` | 61.1 | 11.8 | 5.2× |
| S9 | ערכי סינון (DISTINCT) | `GET /api/requests/filter-options` | 75.3 | 8.00 | 9.4× |
| W | עדכון סטטוס בודד (כתיבה + Audit) | `PATCH /api/requests/{id}/status` | 1.68 | 2.06 | 0.8× |

## האינדקסים שנמדדו

```sql
CREATE INDEX "IX_Requests_AssignedTo_CreatedAt" ON "Requests" ("AssignedTo", "CreatedAt");
CREATE INDEX "IX_Requests_CreatedAt" ON "Requests" ("CreatedAt");
CREATE INDEX "IX_Requests_OrganizationName" ON "Requests" ("OrganizationName");
CREATE INDEX "IX_Requests_Status_Priority_CreatedAt" ON "Requests" ("Status", "Priority", "CreatedAt");
```

## Query Plans

### S1 – רשימה – עמוד ראשון (ברירת מחדל)

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN Requests</pre> | <pre>SCAN Requests USING COVERING INDEX IX_Requests_OrganizationName</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p1 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SCAN r USING INDEX IX_Requests_CreatedAt</pre> |


### S2 – סינון סטטוס + עדיפות

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
WHERE "r"."Status" IN (@statuses1, @statuses2) AND "r"."Priority" = @priorities1
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r</pre> | <pre>SEARCH r USING COVERING INDEX IX_Requests_Status_Priority_CreatedAt (Status=? AND Priority=?)</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
WHERE "r"."Status" IN (@statuses1, @statuses2) AND "r"."Priority" = @priorities1
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p3 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SEARCH r USING INDEX IX_Requests_Status_Priority_CreatedAt (Status=? AND Priority=?)<br>USE TEMP B-TREE FOR ORDER BY</pre> |


### S3 – סינון מטפל + טווח תאריכים

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
WHERE "r"."AssignedTo" = @assignedTo AND "r"."CreatedAt" >= @fromUtc AND "r"."CreatedAt" < @toUtc
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r</pre> | <pre>SEARCH r USING COVERING INDEX IX_Requests_AssignedTo_CreatedAt (AssignedTo=? AND CreatedAt&gt;? AND CreatedAt&lt;?)</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
WHERE "r"."AssignedTo" = @assignedTo AND "r"."CreatedAt" >= @fromUtc AND "r"."CreatedAt" < @toUtc
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p4 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SEARCH r USING INDEX IX_Requests_AssignedTo_CreatedAt (AssignedTo=? AND CreatedAt&gt;? AND CreatedAt&lt;?)</pre> |


### S4 – סינון ארגון (התאמה מדויקת)

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
WHERE "r"."OrganizationName" = @organization
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r</pre> | <pre>SEARCH r USING COVERING INDEX IX_Requests_OrganizationName (OrganizationName=?)</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
WHERE "r"."OrganizationName" = @organization
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p2 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SEARCH r USING INDEX IX_Requests_OrganizationName (OrganizationName=?)<br>USE TEMP B-TREE FOR ORDER BY</pre> |


### S5 – חיפוש טקסט חופשי

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
WHERE "r"."Title" LIKE @pattern ESCAPE '\' OR "r"."OrganizationName" LIKE @pattern ESCAPE '\'
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r</pre> | <pre>SCAN r</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
WHERE "r"."Title" LIKE @pattern ESCAPE '\' OR "r"."OrganizationName" LIKE @pattern ESCAPE '\'
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p5 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SCAN r USING INDEX IX_Requests_CreatedAt</pre> |


### S6 – מיון לפי שם ארגון

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN Requests</pre> | <pre>SCAN Requests USING COVERING INDEX IX_Requests_OrganizationName</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
ORDER BY "r"."OrganizationName", "r"."Id"
LIMIT @p1 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SCAN r USING INDEX IX_Requests_OrganizationName</pre> |


### S7 – עמוד עמוק (OFFSET גדול)

**שאילתה 1:**

```sql
SELECT COUNT(*)
FROM "Requests" AS "r"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN Requests</pre> | <pre>SCAN Requests USING COVERING INDEX IX_Requests_OrganizationName</pre> |

**שאילתה 2:**

```sql
SELECT "r"."Id", "r"."Title", "r"."OrganizationName", "r"."Status", "r"."Priority", "r"."AssignedTo", "r"."CreatedAt", "r"."UpdatedAt", "r"."Version"
FROM "Requests" AS "r"
ORDER BY "r"."CreatedAt" DESC, "r"."Id" DESC
LIMIT @p1 OFFSET @p
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>SCAN r USING INDEX IX_Requests_CreatedAt</pre> |


### S8 – נתונים מסכמים (בלי Cache)

**שאילתה 1:**

```sql
SELECT "r"."Status", "r"."Priority", COUNT(*) AS "Count"
FROM "Requests" AS "r"
GROUP BY "r"."Status", "r"."Priority"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>SCAN r<br>USE TEMP B-TREE FOR GROUP BY</pre> | <pre>SCAN r USING COVERING INDEX IX_Requests_Status_Priority_CreatedAt</pre> |


### S9 – ערכי סינון (DISTINCT)

**שאילתה 1:**

```sql
SELECT "r0"."OrganizationName"
FROM (
    SELECT DISTINCT "r"."OrganizationName"
    FROM "Requests" AS "r"
) AS "r0"
ORDER BY "r0"."OrganizationName"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>CO-ROUTINE r0<br>  SCAN r<br>  USE TEMP B-TREE FOR DISTINCT<br>SCAN r0<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>CO-ROUTINE r0<br>  SCAN r USING COVERING INDEX IX_Requests_OrganizationName<br>SCAN r0<br>USE TEMP B-TREE FOR ORDER BY</pre> |

**שאילתה 2:**

```sql
SELECT "r0"."AssignedTo"
FROM (
    SELECT DISTINCT "r"."AssignedTo"
    FROM "Requests" AS "r"
    WHERE "r"."AssignedTo" IS NOT NULL
) AS "r0"
ORDER BY "r0"."AssignedTo"
```

| בלי אינדקסים | עם אינדקסים |
|---|---|
| <pre>CO-ROUTINE r0<br>  SCAN r<br>  USE TEMP B-TREE FOR DISTINCT<br>SCAN r0<br>USE TEMP B-TREE FOR ORDER BY</pre> | <pre>CO-ROUTINE r0<br>  SEARCH r USING COVERING INDEX IX_Requests_AssignedTo_CreatedAt (AssignedTo&gt;?)<br>SCAN r0<br>USE TEMP B-TREE FOR ORDER BY</pre> |

