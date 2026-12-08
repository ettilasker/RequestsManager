using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;
using System.Net.Http.Json;

namespace RequestsManager.Tests.Integration;

/// <summary>Cache + Invalidation מקצה לקצה: הנתון נשמר ב-Cache, ומתעדכן מיד אחרי שינוי סטטוס.</summary>
public sealed class SummaryCacheApiTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public SummaryCacheApiTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Summary_IsCached_AndInvalidatedImmediatelyAfterStatusChange()
    {
        var first = await GetSummaryAsync();
        var second = await GetSummaryAsync();
        Assert.Equal(first.GeneratedAt, second.GeneratedAt); // הוגש מה-Cache, לא חושב מחדש

        var request = await _client.FirstWithStatusAsync(RequestStatus.New);
        (await _client.PatchStatusAsync(request.Id, RequestStatus.InProgress, request.Version)).EnsureSuccessStatusCode();

        var afterUpdate = await GetSummaryAsync();
        Assert.True(afterUpdate.GeneratedAt > first.GeneratedAt);
        Assert.Equal(Count(first, RequestStatus.New) - 1, Count(afterUpdate, RequestStatus.New));
        Assert.Equal(Count(first, RequestStatus.InProgress) + 1, Count(afterUpdate, RequestStatus.InProgress));
        Assert.Equal(first.TotalCount, afterUpdate.TotalCount);
    }

    private async Task<RequestsSummaryDto> GetSummaryAsync() =>
        (await _client.GetFromJsonAsync<RequestsSummaryDto>("/api/requests/summary", ApiFactory.Json))!;

    private static int Count(RequestsSummaryDto summary, RequestStatus status) =>
        summary.ByStatus.Single(s => s.Status == status).Count;
}
