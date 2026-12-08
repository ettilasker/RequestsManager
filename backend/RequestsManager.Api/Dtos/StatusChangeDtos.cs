using System.ComponentModel.DataAnnotations;
using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Dtos;

/// <summary>גוף הבקשה לעדכון סטטוס של פנייה בודדת.</summary>
public sealed class UpdateStatusRequest
{
    /// <summary>
    /// Nullable + [Required]: בלי זה, שדה חסר היה מתפרש בשקט כ-New (ערך ברירת המחדל של ה-Enum).
    /// </summary>
    [Required]
    public RequestStatus? NewStatus { get; init; }

    /// <summary>ה-Version שהלקוח ראה. אם הפנייה השתנתה מאז ⇒ 409 Conflict.</summary>
    [Range(1, int.MaxValue)]
    public int Version { get; init; }

    /// <summary>
    /// מי מבצע את השינוי (נשמר ב-Audit). במערכת עם הזדהות הערך יילקח מה-Claims
    /// של המשתמש המחובר ולא מגוף הבקשה; ראו DECISIONS.md › D9.
    /// </summary>
    [Required]
    [StringLength(100)]
    public string? ChangedBy { get; init; }
}

/// <summary>עדכון סטטוס של עד 100 פניות לאותו סטטוס חדש.</summary>
public sealed class BulkUpdateStatusRequest : IValidatableObject
{
    public const int MaxItems = 100;

    [Required]
    public RequestStatus? NewStatus { get; init; }

    [Required]
    [StringLength(100)]
    public string? ChangedBy { get; init; }

    /// <summary>לכל פנייה – ה-Version שהלקוח ראה, כך שכל פנייה מוגנת מ-Lost Update בנפרד.</summary>
    [Required]
    [MinLength(1)]
    [MaxLength(MaxItems)]
    public List<BulkStatusItem>? Items { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var duplicateIds = (Items ?? []).GroupBy(i => i.Id).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicateIds.Count > 0)
        {
            yield return new ValidationResult(
                $"Each request may appear only once. Duplicate ids: {string.Join(", ", duplicateIds)}.",
                [nameof(Items)]);
        }
    }
}

public sealed class BulkStatusItem
{
    [Range(1, int.MaxValue)]
    public int Id { get; init; }

    [Range(1, int.MaxValue)]
    public int Version { get; init; }
}

public enum StatusChangeOutcome
{
    Updated,
    NotFound,
    Conflict,
    InvalidTransition
}

/// <summary>
/// תוצאת שינוי סטטוס לפנייה אחת.
/// <paramref name="Request"/> = המצב העדכני: אחרי העדכון (Updated), או המצב הנוכחי ב-DB
/// (Conflict / InvalidTransition), כדי שהלקוח יוכל להציג אותו בלי בקשה נוספת. null כשהפנייה לא קיימת.
/// </summary>
public sealed record StatusChangeResult(int Id, StatusChangeOutcome Outcome, string? Message, RequestDto? Request);

public sealed record BulkUpdateStatusResponse(int Requested, int Updated, int Failed, IReadOnlyList<StatusChangeResult> Results);

public sealed record RequestStatusChangeDto(
    long Id,
    RequestStatus PreviousStatus,
    RequestStatus NewStatus,
    DateTime ChangedAt,
    string ChangedBy);

public sealed record StatusTransitionDto(RequestStatus Status, IReadOnlyList<RequestStatus> AllowedNext);
