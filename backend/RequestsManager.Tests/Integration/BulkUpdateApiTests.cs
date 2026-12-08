using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Integration;

public sealed class BulkUpdateApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public BulkUpdateApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    /// <summary>
    /// Partial Success: פנייה אחת מכל סוג כישלון לא מונעת את עדכון התקינות,
    /// ופניות שנכשלו לא משתנות ב-DB.
    /// </summary>
    [Fact]
    public async Task MixedItems_UpdatesValidOnes_AndReportsEachFailure()
    {
        var valid1 = await _client.FirstWithStatusAsync(RequestStatus.New, skip: 0);
        var valid2 = await _client.FirstWithStatusAsync(RequestStatus.New, skip: 1);
        var stale = await _client.FirstWithStatusAsync(RequestStatus.New, skip: 2);
        var completed = await _client.FirstWithStatusAsync(RequestStatus.Completed);

        var response = await _client.PostAsJsonAsync("/api/requests/bulk-status", new
        {
            newStatus = RequestStatus.InProgress,
            changedBy = "מיכל מזרחי",
            items = new[]
            {
                new { id = valid1.Id, version = valid1.Version },
                new { id = valid2.Id, version = valid2.Version },
                new { id = 999_999, version = 1 },
                new { id = stale.Id, version = stale.Version + 5 },
                new { id = completed.Id, version = completed.Version }
            }
        }, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.ReadJsonAsync<BulkUpdateStatusResponse>();
        Assert.Equal((5, 2, 3), (result.Requested, result.Updated, result.Failed));

        var outcomes = result.Results.ToDictionary(r => r.Id, r => r.Outcome);
        Assert.Equal(StatusChangeOutcome.Updated, outcomes[valid1.Id]);
        Assert.Equal(StatusChangeOutcome.Updated, outcomes[valid2.Id]);
        Assert.Equal(StatusChangeOutcome.NotFound, outcomes[999_999]);
        Assert.Equal(StatusChangeOutcome.Conflict, outcomes[stale.Id]);
        Assert.Equal(StatusChangeOutcome.InvalidTransition, outcomes[completed.Id]);

        var (statuses, historyRequestIds) = await _factory.QueryDbAsync(async db => (
            await db.Requests.Where(r => new[] { valid1.Id, valid2.Id, stale.Id, completed.Id }.Contains(r.Id))
                .ToDictionaryAsync(r => r.Id, r => r.Status),
            await db.StatusChanges.Select(c => c.RequestId).ToListAsync()));

        Assert.Equal(RequestStatus.InProgress, statuses[valid1.Id]);
        Assert.Equal(RequestStatus.InProgress, statuses[valid2.Id]);
        Assert.Equal(RequestStatus.New, statuses[stale.Id]);
        Assert.Equal(RequestStatus.Completed, statuses[completed.Id]);
        Assert.Equal(new[] { valid1.Id, valid2.Id }.Order(), historyRequestIds.Order()); // Audit רק לתקינות
    }

    [Fact]
    public async Task MoreThan100Items_Returns400()
    {
        var items = Enumerable.Range(1, BulkUpdateStatusRequest.MaxItems + 1).Select(id => new { id, version = 1 });

        var response = await _client.PostAsJsonAsync("/api/requests/bulk-status",
            new { newStatus = RequestStatus.Completed, changedBy = "x", items }, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task DuplicateIds_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/requests/bulk-status", new
        {
            newStatus = RequestStatus.Completed,
            changedBy = "x",
            items = new[] { new { id = 5, version = 1 }, new { id = 5, version = 1 } }
        }, ApiFactory.Json);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True((await response.ReadProblemAsync()).GetProperty("errors").TryGetProperty("Items", out _));
    }
}
