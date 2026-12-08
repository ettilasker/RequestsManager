using RequestsManager.Api.Domain;
using static RequestsManager.Api.Domain.RequestStatus;

namespace RequestsManager.Tests.Unit;

public class StatusTransitionsTests
{
    [Theory]
    [InlineData(New, InProgress, true)]
    [InlineData(New, Waiting, false)]
    [InlineData(New, Completed, false)]
    [InlineData(InProgress, Waiting, true)]
    [InlineData(InProgress, Completed, true)]
    [InlineData(InProgress, New, false)]
    [InlineData(Waiting, InProgress, true)]
    [InlineData(Waiting, Completed, true)]
    [InlineData(Waiting, New, false)]
    [InlineData(Completed, InProgress, false)]
    [InlineData(Completed, New, false)]
    [InlineData(InProgress, InProgress, false)] // אותו סטטוס אינו שינוי
    public void IsAllowed_FollowsTheTransitionTable(RequestStatus from, RequestStatus to, bool expected) =>
        Assert.Equal(expected, StatusTransitions.IsAllowed(from, to));

    [Fact]
    public void Completed_IsFinal() =>
        Assert.Empty(StatusTransitions.AllowedFrom(Completed));
}
