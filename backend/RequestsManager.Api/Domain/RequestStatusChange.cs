namespace RequestsManager.Api.Domain;

/// <summary>
/// רשומת Audit לשינוי סטטוס. נכתבת באותה טרנזקציה של עדכון הפנייה,
/// כך שלא ייתכן שינוי סטטוס ללא היסטוריה (או להפך).
/// </summary>
public class RequestStatusChange
{
    public long Id { get; set; }

    public int RequestId { get; set; }

    public RequestStatus PreviousStatus { get; set; }

    public RequestStatus NewStatus { get; set; }

    /// <summary>UTC.</summary>
    public DateTime ChangedAt { get; set; }

    public required string ChangedBy { get; set; }
}
