using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Caching;
using RequestsManager.Api.Data;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Api.Services;

/// <summary>
/// שאילתות קריאה על פניות. כל הסינון, המיון, הדפדוף וה-Aggregations מתבצעים ב-DB:
/// ה-IQueryable נבנה בהדרגה ומתורגם ל-SQL אחד, ורק העמוד המבוקש (עד 100 שורות) מגיע לזיכרון.
/// </summary>
public sealed class RequestQueryService(AppDbContext db, SummaryCache summaryCache, TimeProvider timeProvider)
{
    private const char LikeEscapeChar = '\\';

    public async Task<PagedResult<RequestDto>> GetPageAsync(RequestListQuery query, CancellationToken cancellationToken)
    {
        // AsNoTracking: קריאה בלבד, אין צורך ב-Change Tracking.
        var filtered = ApplyFilters(db.Requests.AsNoTracking(), query);

        var totalCount = await filtered.CountAsync(cancellationToken);

        var items = await ApplySorting(filtered, query.SortBy, query.SortDirection)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(RequestDto.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<RequestDto>(items, query.Page, query.PageSize, totalCount);
    }

    public Task<RequestDto?> GetByIdAsync(int id, CancellationToken cancellationToken) =>
        db.Requests.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(RequestDto.Projection)
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// שמות הארגונים והמטפלים הקיימים, לרשימות הבחירה בסינון. SELECT DISTINCT ב-DB,
    /// ולכן מוחזרים רק הערכים (כ-900 מחרוזות) ולא הפניות.
    /// </summary>
    public async Task<FilterOptionsDto> GetFilterOptionsAsync(CancellationToken cancellationToken)
    {
        var organizations = await db.Requests
            .Select(r => r.OrganizationName)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);

        var assignees = await db.Requests
            .Where(r => r.AssignedTo != null)
            .Select(r => r.AssignedTo!)
            .Distinct()
            .OrderBy(name => name)
            .ToListAsync(cancellationToken);

        return new FilterOptionsDto(organizations, assignees);
    }

    /// <summary>היסטוריית שינויי הסטטוס של פנייה, מהחדש לישן. null אם הפנייה לא קיימת.</summary>
    public async Task<IReadOnlyList<RequestStatusChangeDto>?> GetHistoryAsync(int requestId, CancellationToken cancellationToken)
    {
        if (!await db.Requests.AnyAsync(r => r.Id == requestId, cancellationToken))
        {
            return null;
        }

        // נתמך ע"י האינדקס (RequestId, ChangedAt).
        return await db.StatusChanges.AsNoTracking()
            .Where(c => c.RequestId == requestId)
            .OrderByDescending(c => c.ChangedAt)
            .ThenByDescending(c => c.Id)
            .Select(c => new RequestStatusChangeDto(c.Id, c.PreviousStatus, c.NewStatus, c.ChangedAt, c.ChangedBy))
            .ToListAsync(cancellationToken);
    }

    /// <summary>נתונים מסכמים, מה-Cache כשאפשר (ראו <see cref="SummaryCache"/>).</summary>
    public Task<RequestsSummaryDto> GetSummaryAsync(CancellationToken cancellationToken) =>
        summaryCache.GetOrCreateAsync(ComputeSummaryAsync, cancellationToken);

    private async Task<RequestsSummaryDto> ComputeSummaryAsync(CancellationToken cancellationToken)
    {
        // שאילתה אחת (סריקה אחת) עם GROUP BY Status, Priority מחזירה לכל היותר 12 שורות.
        // שני הפילוחים (לפי סטטוס ולפי עדיפות) מחושבים מהן, במקום שתי סריקות של הטבלה.
        var groups = await db.Requests
            .GroupBy(r => new { r.Status, r.Priority })
            .Select(g => new { g.Key.Status, g.Key.Priority, Count = g.Count() })
            .ToListAsync(cancellationToken);

        // כל ערכי ה-Enum מופיעים בתשובה, גם כשהכמות 0, כדי שללקוח יהיה מבנה קבוע.
        var byStatus = Enum.GetValues<RequestStatus>()
            .Select(s => new StatusCountDto(s, groups.Where(g => g.Status == s).Sum(g => g.Count)))
            .ToList();
        var byPriority = Enum.GetValues<RequestPriority>()
            .Select(p => new PriorityCountDto(p, groups.Where(g => g.Priority == p).Sum(g => g.Count)))
            .ToList();

        var total = byStatus.Sum(s => s.Count);
        var open = total - byStatus.Single(s => s.Status == RequestStatus.Completed).Count;

        return new RequestsSummaryDto(total, open, byStatus, byPriority, timeProvider.GetUtcNow().UtcDateTime);
    }

    private static IQueryable<ServiceRequest> ApplyFilters(IQueryable<ServiceRequest> requests, RequestListQuery query)
    {
        if (query.Status is { Length: > 0 } statuses)
        {
            requests = requests.Where(r => statuses.Contains(r.Status)); // SQL: Status IN (...)
        }

        if (query.Priority is { Length: > 0 } priorities)
        {
            requests = requests.Where(r => priorities.Contains(r.Priority));
        }

        if (!string.IsNullOrWhiteSpace(query.OrganizationName))
        {
            var organization = query.OrganizationName.Trim();
            requests = requests.Where(r => r.OrganizationName == organization);
        }

        if (!string.IsNullOrWhiteSpace(query.AssignedTo))
        {
            var assignedTo = query.AssignedTo.Trim();
            requests = requests.Where(r => r.AssignedTo == assignedTo);
        }

        if (query.CreatedFrom is { } from)
        {
            var fromUtc = from.UtcDateTime;
            requests = requests.Where(r => r.CreatedAt >= fromUtc);
        }

        if (query.CreatedTo is { } to)
        {
            var toUtc = to.UtcDateTime;
            requests = requests.Where(r => r.CreatedAt < toUtc);
        }

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // הקלט עובר Escape כדי ש-% ו-_ שהמשתמש הקליד ייחשבו לתווים רגילים ולא ל-Wildcards.
            var pattern = $"%{EscapeLikePattern(query.Search.Trim())}%";
            requests = requests.Where(r =>
                EF.Functions.Like(r.Title, pattern, LikeEscapeChar.ToString()) ||
                EF.Functions.Like(r.OrganizationName, pattern, LikeEscapeChar.ToString()));
        }

        return requests;
    }

    /// <summary>
    /// מיון לפי השדה המבוקש, ואחריו Id כמפתח משני: כך הסדר יציב ודטרמיניסטי,
    /// ושורות עם ערך זהה (למשל אותה עדיפות) לא "קופצות" בין עמודים.
    /// </summary>
    private static IOrderedQueryable<ServiceRequest> ApplySorting(
        IQueryable<ServiceRequest> requests, RequestSortField sortBy, SortDirection direction)
    {
        var descending = direction == SortDirection.Desc;

        var ordered = sortBy switch
        {
            RequestSortField.CreatedAt => OrderBy(requests, r => r.CreatedAt, descending),
            RequestSortField.UpdatedAt => OrderBy(requests, r => r.UpdatedAt, descending),
            RequestSortField.Priority => OrderBy(requests, r => r.Priority, descending),
            RequestSortField.Status => OrderBy(requests, r => r.Status, descending),
            RequestSortField.Title => OrderBy(requests, r => r.Title, descending),
            RequestSortField.OrganizationName => OrderBy(requests, r => r.OrganizationName, descending),
            _ => throw new ArgumentOutOfRangeException(nameof(sortBy), sortBy, null)
        };

        return descending ? ordered.ThenByDescending(r => r.Id) : ordered.ThenBy(r => r.Id);
    }

    private static IOrderedQueryable<ServiceRequest> OrderBy<TKey>(
        IQueryable<ServiceRequest> requests, Expression<Func<ServiceRequest, TKey>> keySelector, bool descending) =>
        descending ? requests.OrderByDescending(keySelector) : requests.OrderBy(keySelector);

    private static string EscapeLikePattern(string value) => value
        .Replace(LikeEscapeChar.ToString(), $"{LikeEscapeChar}{LikeEscapeChar}")
        .Replace("%", $"{LikeEscapeChar}%")
        .Replace("_", $"{LikeEscapeChar}_");
}
