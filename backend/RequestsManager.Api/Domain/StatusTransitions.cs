namespace RequestsManager.Api.Domain;

/// <summary>
/// חוקי מעבר הסטטוס – מקור אמת יחיד. השרת אוכף אותם, והלקוח מקבל אותם מה-API
/// (GET /api/requests/status-transitions) במקום לשכפל אותם.
/// <code>
/// New ──► InProgress ──► Completed
///            ▲  │           ▲
///            │  ▼           │
///           Waiting ────────┘
/// </code>
/// Completed הוא סטטוס סופי. מעבר לאותו סטטוס אינו "שינוי" ולכן אינו מותר.
/// </summary>
public static class StatusTransitions
{
    private static readonly Dictionary<RequestStatus, RequestStatus[]> Allowed = new()
    {
        [RequestStatus.New] = [RequestStatus.InProgress],
        [RequestStatus.InProgress] = [RequestStatus.Waiting, RequestStatus.Completed],
        [RequestStatus.Waiting] = [RequestStatus.InProgress, RequestStatus.Completed],
        [RequestStatus.Completed] = []
    };

    public static bool IsAllowed(RequestStatus from, RequestStatus to) => Allowed[from].Contains(to);

    public static IReadOnlyList<RequestStatus> AllowedFrom(RequestStatus from) => Allowed[from];
}
