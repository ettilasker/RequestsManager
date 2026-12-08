namespace RequestsManager.Api.Domain;

/// <summary>
/// עדיפות הפנייה. נשמרת כמספר כך שמיון לפי Priority הוא Low → High.
/// </summary>
public enum RequestPriority
{
    Low = 0,
    Medium = 1,
    High = 2
}
