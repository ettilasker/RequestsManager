using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Caching;
using RequestsManager.Api.Data;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Api.Services;

/// <summary>
/// שינוי סטטוס של פנייה אחת או של כמה פניות (Bulk). שני המקרים עוברים באותה ליבה,
/// כך שהכללים (קיום, Version, מעבר מותר, Audit) נאכפים במקום אחד.
///
/// <para><b>Partial Success:</b> כל פנייה נבדקת בנפרד. פנייה שלא קיימת, שהשתנתה בינתיים
/// או שהמעבר שלה אסור לא מונעת את עדכון האחרות. כל הפניות התקינות ורשומות ה-Audit שלהן
/// נשמרות ב-SaveChanges אחד, כלומר בטרנזקציה אחת.</para>
///
/// <para><b>Concurrency:</b> ‏Version הוא Concurrency Token, ולכן כל UPDATE כולל
/// <c>WHERE Id = @id AND Version = @loadedVersion</c>. אם פנייה השתנתה בין הטעינה לשמירה,
/// השמירה כולה נכשלת ומבוטלת. במקרה כזה טוענים מחדש ומנסים שוב: בניסיון הבא אותה פנייה
/// תזוהה כ-Conflict, והשאר יישמרו.</para>
/// </summary>
public sealed class RequestStatusService(
    AppDbContext db, SummaryCache summaryCache, TimeProvider timeProvider, ILogger<RequestStatusService> logger)
{
    private const int MaxSaveAttempts = 3;

    public sealed record StatusChangeItem(int Id, int ExpectedVersion);

    public async Task<IReadOnlyList<StatusChangeResult>> ChangeStatusAsync(
        IReadOnlyList<StatusChangeItem> items, RequestStatus newStatus, string changedBy, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            db.ChangeTracker.Clear();

            var ids = items.Select(i => i.Id).ToList();
            var requests = await db.Requests
                .Where(r => ids.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, cancellationToken);

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var evaluations = items
                .Select(item => Evaluate(item, requests.GetValueOrDefault(item.Id), newStatus, changedBy, now))
                .ToList();

            if (evaluations.All(e => e.Outcome != StatusChangeOutcome.Updated))
            {
                return ToResults(evaluations);
            }

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                // רק אחרי Commit מוצלח: הנתונים המסכמים השתנו.
                summaryCache.Invalidate();
                LogOutcome(evaluations, newStatus);
                return ToResults(evaluations);
            }
            catch (DbUpdateConcurrencyException)
            {
                // פנייה שנטענה השתנתה ע"י בקשה אחרת לפני השמירה; שום דבר לא נשמר.
                if (attempt < MaxSaveAttempts)
                {
                    logger.LogInformation(
                        "Concurrent modification while saving status changes (attempt {Attempt}); reloading and retrying",
                        attempt);
                    continue;
                }

                logger.LogWarning("Status change abandoned after {Attempts} attempts due to concurrent modifications", attempt);
                return ToResults(evaluations.Select(e => e.Outcome == StatusChangeOutcome.Updated
                    // Request = null: הישות בזיכרון מכילה שינוי שלא נשמר, ואסור להחזיר אותה כמצב אמיתי.
                    ? e with { Outcome = StatusChangeOutcome.Conflict, Message = "The request was modified concurrently. Please reload and try again.", Request = null }
                    : e));
            }
        }
    }

    /// <summary>
    /// סדר הבדיקות חשוב: קודם Version ואחר כך חוקיות המעבר. אם הלקוח ראה מצב ישן,
    /// אין טעם להעריך את המעבר שביקש ביחס למצב שהוא לא ראה; התשובה הנכונה היא "רענן" (409).
    /// </summary>
    private Evaluation Evaluate(StatusChangeItem item, ServiceRequest? request, RequestStatus newStatus, string changedBy, DateTime now)
    {
        if (request is null)
        {
            return new Evaluation(item.Id, StatusChangeOutcome.NotFound, $"Request {item.Id} does not exist.", null);
        }

        if (request.Version != item.ExpectedVersion)
        {
            return new Evaluation(item.Id, StatusChangeOutcome.Conflict,
                $"Request {item.Id} was modified by another user (expected version {item.ExpectedVersion}, current version {request.Version}).",
                request);
        }

        if (!StatusTransitions.IsAllowed(request.Status, newStatus))
        {
            var allowed = StatusTransitions.AllowedFrom(request.Status);
            var allowedText = allowed.Count == 0 ? "none (final status)" : string.Join(", ", allowed);
            return new Evaluation(item.Id, StatusChangeOutcome.InvalidTransition,
                $"Cannot change status from {request.Status} to {newStatus}. Allowed: {allowedText}.",
                request);
        }

        // Status, ‏UpdatedAt ו-Version מתעדכנים יחד; רשומת ה-Audit נשמרת באותו SaveChanges.
        db.StatusChanges.Add(request.ChangeStatus(newStatus, changedBy, now));
        return new Evaluation(item.Id, StatusChangeOutcome.Updated, null, request);
    }

    private void LogOutcome(List<Evaluation> evaluations, RequestStatus newStatus)
    {
        // נרשמים מזהים ותוצאות בלבד, בלי תוכן הפניות.
        var updated = evaluations.Count(e => e.Outcome == StatusChangeOutcome.Updated);
        logger.LogInformation(
            "Status change to {NewStatus}: {Updated}/{Requested} updated, {Conflicts} conflicts, {NotFound} not found, {Invalid} invalid transitions",
            newStatus, updated, evaluations.Count,
            evaluations.Count(e => e.Outcome == StatusChangeOutcome.Conflict),
            evaluations.Count(e => e.Outcome == StatusChangeOutcome.NotFound),
            evaluations.Count(e => e.Outcome == StatusChangeOutcome.InvalidTransition));
    }

    private static List<StatusChangeResult> ToResults(IEnumerable<Evaluation> evaluations) =>
        [.. evaluations.Select(e => new StatusChangeResult(
            e.Id, e.Outcome, e.Message, e.Request is null ? null : RequestDto.FromEntity(e.Request)))];

    private sealed record Evaluation(int Id, StatusChangeOutcome Outcome, string? Message, ServiceRequest? Request);
}
