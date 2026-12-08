using Microsoft.Extensions.Caching.Memory;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Api.Caching;

/// <summary>
/// Cache לנתונים המסכמים (GET /api/requests/summary).
///
/// <para><b>למה דווקא הנתון הזה:</b> הוא נקרא בכל טעינה של מסך הרשימה ע"י כל המשתמשים,
/// הוא מחייב סריקה של כל הטבלה (GROUP BY על 100,000 שורות), והוא זהה לכל המשתמשים
/// (לא תלוי בסינון). לעומת זאת, רשימת הפניות תלויה בצירוף פרמטרים כמעט ייחודי לכל בקשה,
/// כך ש-Cache שלה כמעט לא היה מקבל פגיעות.</para>
///
/// <para><b>Expiration:</b> ‏60 שניות (Absolute), רשת ביטחון למקרה של שינוי שלא עבר דרך
/// ה-API (למשל עדכון ישיר ב-DB).</para>
///
/// <para><b>Invalidation:</b> כל שינוי סטטוס מוצלח קורא ל-<see cref="Invalidate"/>.
/// המפתח כולל "דור" (Generation) שעולה בכל Invalidation. בלי זה ייתכן Race:
/// בקשה שהתחילה לחשב לפני העדכון מסיימת אחריו ושומרת ב-Cache ערך ישן לעוד 60 שניות.
/// עם הדור, ערך כזה נשמר תחת המפתח של הדור הקודם, שאף אחד כבר לא קורא.</para>
///
/// <para><b>Lifetime:</b> ‏Singleton. הדור הוא מצב משותף לכל הבקשות, ו-IMemoryCache עצמו Singleton.</para>
/// </summary>
public sealed class SummaryCache(IMemoryCache cache, ILogger<SummaryCache> logger)
{
    public static readonly TimeSpan TimeToLive = TimeSpan.FromSeconds(60);

    private long _generation;

    public async Task<RequestsSummaryDto> GetOrCreateAsync(
        Func<CancellationToken, Task<RequestsSummaryDto>> factory, CancellationToken cancellationToken)
    {
        // הדור נקרא לפני החישוב. אם תהיה Invalidation בזמן החישוב, התוצאה תישמר תחת הדור הישן.
        var key = KeyFor(Interlocked.Read(ref _generation));

        if (cache.TryGetValue(key, out RequestsSummaryDto? cached) && cached is not null)
        {
            return cached;
        }

        logger.LogDebug("Summary cache miss ({Key}); computing", key);
        var summary = await factory(cancellationToken);
        cache.Set(key, summary, TimeToLive);
        return summary;
    }

    public void Invalidate()
    {
        var previousGeneration = Interlocked.Increment(ref _generation) - 1;
        cache.Remove(KeyFor(previousGeneration));
        logger.LogDebug("Summary cache invalidated (generation {Generation})", previousGeneration + 1);
    }

    private static string KeyFor(long generation) => $"requests:summary:{generation}";
}
