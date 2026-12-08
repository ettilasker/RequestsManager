using System.Linq.Expressions;
using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Dtos;

/// <summary>פנייה כפי שהיא חשופה ב-API. ישויות ה-DB לא יוצאות מה-API.</summary>
public sealed record RequestDto(
    int Id,
    string Title,
    string OrganizationName,
    RequestStatus Status,
    RequestPriority Priority,
    string? AssignedTo,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    int Version)
{
    /// <summary>
    /// מיפוי כ-Expression: EF מתרגם אותו ל-SELECT של העמודות הנדרשות בלבד,
    /// ואותו מיפוי משמש את כל השאילתות (בלי שכפול).
    /// </summary>
    public static readonly Expression<Func<ServiceRequest, RequestDto>> Projection = r => new RequestDto(
        r.Id, r.Title, r.OrganizationName, r.Status, r.Priority, r.AssignedTo, r.CreatedAt, r.UpdatedAt, r.Version);

    private static readonly Func<ServiceRequest, RequestDto> CompiledProjection = Projection.Compile();

    /// <summary>אותו מיפוי, עבור ישות שכבר נטענה לזיכרון (למשל אחרי עדכון).</summary>
    public static RequestDto FromEntity(ServiceRequest request) => CompiledProjection(request);
}
