namespace RequestsManager.Api.Domain;

/// <summary>
/// פנייה/בקשה שהתקבלה מארגון או ממעסיק.
/// השם ServiceRequest (ולא Request) נבחר כדי למנוע בלבול עם HttpRequest.
/// </summary>
public class ServiceRequest
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public required string OrganizationName { get; set; }

    public RequestStatus Status { get; set; }

    public RequestPriority Priority { get; set; }

    /// <summary>שם המטפל. null = טרם שובץ מטפל.</summary>
    public string? AssignedTo { get; set; }

    /// <summary>UTC.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>UTC. מתעדכן בכל שינוי.</summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Concurrency Token: עולה ב-1 בכל עדכון. עדכון מתבצע רק אם ה-Version
    /// שהלקוח ראה זהה ל-Version שב-DB (UPDATE ... WHERE Id = @id AND Version = @version).
    /// </summary>
    public int Version { get; set; }

    /// <summary>
    /// המקום היחיד שבו משתנה סטטוס: מעדכן Status, ‏UpdatedAt ו-Version יחד (עקביות),
    /// ומחזיר את רשומת ה-Audit שיש לשמור באותה טרנזקציה.
    /// </summary>
    public RequestStatusChange ChangeStatus(RequestStatus newStatus, string changedBy, DateTime changedAtUtc)
    {
        if (!StatusTransitions.IsAllowed(Status, newStatus))
        {
            // הגנה: ה-Service בודק את המעבר לפני הקריאה, כך שהגעה לכאן היא באג.
            throw new InvalidOperationException($"Status transition {Status} → {newStatus} is not allowed.");
        }

        var change = new RequestStatusChange
        {
            RequestId = Id,
            PreviousStatus = Status,
            NewStatus = newStatus,
            ChangedAt = changedAtUtc,
            ChangedBy = changedBy
        };

        Status = newStatus;
        UpdatedAt = changedAtUtc;
        Version++;

        return change;
    }
}
