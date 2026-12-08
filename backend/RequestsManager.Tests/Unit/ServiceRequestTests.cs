using RequestsManager.Api.Domain;

namespace RequestsManager.Tests.Unit;

public class ServiceRequestTests
{
    private static readonly DateTime CreatedAt = new(2026, 1, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = new(2026, 1, 2, 9, 30, 0, DateTimeKind.Utc);

    [Fact]
    public void ChangeStatus_ValidTransition_UpdatesStatusVersionAndTimestampTogether_AndReturnsAudit()
    {
        var request = NewRequest(RequestStatus.New, version: 4);

        var change = request.ChangeStatus(RequestStatus.InProgress, "דנה כהן", Now);

        Assert.Equal(RequestStatus.InProgress, request.Status);
        Assert.Equal(5, request.Version);
        Assert.Equal(Now, request.UpdatedAt);

        Assert.Equal(request.Id, change.RequestId);
        Assert.Equal(RequestStatus.New, change.PreviousStatus);
        Assert.Equal(RequestStatus.InProgress, change.NewStatus);
        Assert.Equal(Now, change.ChangedAt);
        Assert.Equal("דנה כהן", change.ChangedBy);
    }

    [Fact]
    public void ChangeStatus_InvalidTransition_ThrowsAndLeavesRequestUnchanged()
    {
        var request = NewRequest(RequestStatus.Completed, version: 2);

        Assert.Throws<InvalidOperationException>(() => request.ChangeStatus(RequestStatus.New, "x", Now));

        Assert.Equal(RequestStatus.Completed, request.Status);
        Assert.Equal(2, request.Version);
        Assert.Equal(CreatedAt, request.UpdatedAt);
    }

    private static ServiceRequest NewRequest(RequestStatus status, int version) => new()
    {
        Id = 7,
        Title = "בקשה לבדיקה",
        OrganizationName = "ארגון לבדיקה",
        Status = status,
        Priority = RequestPriority.Medium,
        CreatedAt = CreatedAt,
        UpdatedAt = CreatedAt,
        Version = version
    };
}
