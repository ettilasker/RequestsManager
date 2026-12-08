using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Dtos;

/// <summary>נתונים מסכמים על כלל הפניות (Aggregations).</summary>
/// <param name="GeneratedAt">מתי חושב הנתון (UTC); חשוב כשהנתון מגיע מ-Cache.</param>
public sealed record RequestsSummaryDto(
    int TotalCount,
    int OpenCount,
    IReadOnlyList<StatusCountDto> ByStatus,
    IReadOnlyList<PriorityCountDto> ByPriority,
    DateTime GeneratedAt);

public sealed record StatusCountDto(RequestStatus Status, int Count);

public sealed record PriorityCountDto(RequestPriority Priority, int Count);
