using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Integration;

/// <summary>
/// עדכון סטטוס, Optimistic Concurrency והיסטוריה. כל בדיקה מקבלת API ו-DB משלה
/// (ולא Class Fixture), כי הבדיקות משנות נתונים ואסור שישפיעו זו על זו.
/// </summary>
public sealed class StatusUpdateApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public StatusUpdateApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task ValidUpdate_Returns200_UpdatesVersionAndTimestamp_AndWritesHistory()
    {
        var before = await _client.FirstWithStatusAsync(RequestStatus.New);

        var response = await _client.PatchStatusAsync(before.Id, RequestStatus.InProgress, before.Version, "דנה כהן");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.ReadJsonAsync<RequestDto>();
        Assert.Equal(RequestStatus.InProgress, updated.Status);
        Assert.Equal(before.Version + 1, updated.Version);
        Assert.True(updated.UpdatedAt > before.UpdatedAt);

        var history = await _client.GetFromJsonAsync<List<RequestStatusChangeDto>>(
            $"/api/requests/{before.Id}/history", ApiFactory.Json);
        var entry = Assert.Single(history!);
        Assert.Equal((RequestStatus.New, RequestStatus.InProgress, "דנה כהן"), (entry.PreviousStatus, entry.NewStatus, entry.ChangedBy));
    }

    [Fact]
    public async Task StaleVersion_Returns409_WithCurrentState_AndDoesNotOverwrite()
    {
        var original = await _client.FirstWithStatusAsync(RequestStatus.InProgress);
        await _client.PatchStatusAsync(original.Id, RequestStatus.Waiting, original.Version, "משתמש א");

        // משתמש ב' עדיין רואה את הגרסה המקורית ומנסה לסגור את הפנייה.
        var response = await _client.PatchStatusAsync(original.Id, RequestStatus.Completed, original.Version, "משתמש ב");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        var current = problem.GetProperty("current");
        Assert.Equal("Waiting", current.GetProperty("status").GetString());
        Assert.Equal(original.Version + 1, current.GetProperty("version").GetInt32());

        var stored = await _factory.QueryDbAsync(db => db.Requests.SingleAsync(r => r.Id == original.Id));
        Assert.Equal(RequestStatus.Waiting, stored.Status); // העדכון של משתמש א' לא נדרס (אין Lost Update)
    }

    /// <summary>
    /// Race אמיתי: 10 בקשות מקבילות עם אותו Version. רק אחת יכולה להצליח;
    /// השאר מקבלות 409, ונרשמת היסטוריה אחת בלבד.
    /// </summary>
    [Fact]
    public async Task ConcurrentUpdatesWithSameVersion_ExactlyOneSucceeds()
    {
        var request = await _client.FirstWithStatusAsync(RequestStatus.New);

        var responses = await Task.WhenAll(Enumerable.Range(1, 10).Select(i =>
            _client.PatchStatusAsync(request.Id, RequestStatus.InProgress, request.Version, $"user{i}")));

        Assert.Equal(1, responses.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(9, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));

        var (version, historyCount) = await _factory.QueryDbAsync(async db => (
            (await db.Requests.SingleAsync(r => r.Id == request.Id)).Version,
            await db.StatusChanges.CountAsync(c => c.RequestId == request.Id)));
        Assert.Equal(request.Version + 1, version);
        Assert.Equal(1, historyCount);
    }

    [Fact]
    public async Task TransitionNotAllowed_Returns400_ListingAllowedTransitions()
    {
        var completed = await _client.FirstWithStatusAsync(RequestStatus.Completed);

        var response = await _client.PatchStatusAsync(completed.Id, RequestStatus.InProgress, completed.Version);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var message = (await response.ReadProblemAsync()).GetProperty("errors").GetProperty("NewStatus")[0].GetString();
        Assert.Contains("final status", message);
    }

    [Fact]
    public async Task MissingNewStatus_Returns400_InsteadOfSilentlyDefaultingToNew()
    {
        var request = await _client.FirstWithStatusAsync(RequestStatus.InProgress);

        var response = await _client.PatchAsJsonAsync($"/api/requests/{request.Id}/status",
            new { version = request.Version, changedBy = "x" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadProblemAsync()).GetProperty("errors").TryGetProperty("NewStatus", out _));
    }

    [Fact]
    public async Task UnknownRequest_Returns404()
    {
        var response = await _client.PatchStatusAsync(999_999, RequestStatus.InProgress, version: 1);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
