namespace RequestsManager.Api.Dtos;

/// <summary>ערכים קיימים לסינון בהתאמה מדויקת (רשימות בחירה ב-UI).</summary>
public sealed record FilterOptionsDto(IReadOnlyList<string> Organizations, IReadOnlyList<string> Assignees);
