namespace RequestsManager.Api.Domain;

/// <summary>
/// מחזור החיים של פנייה. הערכים נשמרים כמספר ב-DB,
/// ולכן מיון לפי Status משקף את סדר מחזור החיים.
/// </summary>
public enum RequestStatus
{
    New = 0,
    InProgress = 1,
    Waiting = 2,
    Completed = 3
}
