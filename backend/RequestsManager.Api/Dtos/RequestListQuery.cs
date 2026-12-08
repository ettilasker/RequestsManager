using System.ComponentModel.DataAnnotations;
using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Dtos;

public enum RequestSortField
{
    CreatedAt,
    UpdatedAt,
    Priority,
    Status,
    Title,
    OrganizationName
}

public enum SortDirection
{
    Asc,
    Desc
}

/// <summary>
/// פרמטרי השליפה של רשימת הפניות (Query String). כל הסינונים משולבים ב-AND.
/// ערך Enum לא חוקי, חריגה מהטווחים או טווח תאריכים הפוך ⇒ 400 עם ValidationProblemDetails.
/// </summary>
public sealed class RequestListQuery : IValidatableObject
{
    public const int MaxPageSize = 100;

    /// <summary>תקרה שמונעת גלישה (Overflow) בחישוב (Page - 1) * PageSize.</summary>
    public const int MaxPage = 1_000_000;

    [Range(1, MaxPage)]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize)]
    public int PageSize { get; init; } = 20;

    /// <summary>אחד או יותר: <c>?status=New&amp;status=Waiting</c>.</summary>
    public RequestStatus[]? Status { get; init; }

    /// <summary>אחת או יותר: <c>?priority=High&amp;priority=Medium</c>.</summary>
    public RequestPriority[]? Priority { get; init; }

    /// <summary>התאמה מדויקת לשם הארגון.</summary>
    [StringLength(200)]
    public string? OrganizationName { get; init; }

    /// <summary>התאמה מדויקת לשם המטפל.</summary>
    [StringLength(100)]
    public string? AssignedTo { get; init; }

    /// <summary>חיפוש טקסט חופשי ("מכיל") בכותרת ובשם הארגון.</summary>
    [StringLength(100)]
    public string? Search { get; init; }

    /// <summary>תאריך יצירה – מ- (כולל).</summary>
    public DateTimeOffset? CreatedFrom { get; init; }

    /// <summary>
    /// תאריך יצירה – עד (לא כולל). טווח חצי-פתוח [from, to) מונע כפילויות
    /// בגבולות, וה-UI שולח חצות של היום שאחרי היום האחרון שנבחר.
    /// </summary>
    public DateTimeOffset? CreatedTo { get; init; }

    public RequestSortField SortBy { get; init; } = RequestSortField.CreatedAt;

    public SortDirection SortDirection { get; init; } = SortDirection.Desc;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (CreatedFrom is not null && CreatedTo is not null && CreatedFrom >= CreatedTo)
        {
            yield return new ValidationResult(
                "CreatedFrom must be earlier than CreatedTo.",
                [nameof(CreatedFrom), nameof(CreatedTo)]);
        }
    }
}
