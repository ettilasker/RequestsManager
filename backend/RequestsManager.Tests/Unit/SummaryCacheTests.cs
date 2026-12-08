using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using RequestsManager.Api.Caching;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Unit;

public class SummaryCacheTests
{
    private readonly SummaryCache _cache = new(new MemoryCache(new MemoryCacheOptions()), NullLogger<SummaryCache>.Instance);
    private int _computations;

    [Fact]
    public async Task SecondRead_IsServedFromCache()
    {
        var first = await _cache.GetOrCreateAsync(Compute, CancellationToken.None);
        var second = await _cache.GetOrCreateAsync(Compute, CancellationToken.None);

        Assert.Equal(1, _computations);
        Assert.Same(first, second);
    }

    [Fact]
    public async Task Invalidate_ForcesRecomputation()
    {
        await _cache.GetOrCreateAsync(Compute, CancellationToken.None);

        _cache.Invalidate();
        var afterInvalidate = await _cache.GetOrCreateAsync(Compute, CancellationToken.None);

        Assert.Equal(2, _computations);
        Assert.Equal(2, afterInvalidate.TotalCount);
    }

    /// <summary>
    /// ה-Race שה"דור" (Generation) מונע: חישוב שהתחיל לפני עדכון ומסתיים אחריו
    /// לא יכול "לנעול" ערך ישן ב-Cache. הקריאה הבאה מחשבת מחדש.
    /// </summary>
    [Fact]
    public async Task ComputationThatStartedBeforeInvalidate_IsNotServedAfterIt()
    {
        var release = new TaskCompletionSource();
        var staleRead = _cache.GetOrCreateAsync(async _ =>
        {
            await release.Task; // החישוב "תקוע" באמצע...
            return Summary(totalCount: -1); // ...ומחזיר ערך שחושב לפני העדכון
        }, CancellationToken.None);

        _cache.Invalidate(); // בינתיים: עדכון סטטוס הסתיים
        release.SetResult();
        await staleRead;

        var next = await _cache.GetOrCreateAsync(Compute, CancellationToken.None);

        Assert.NotEqual(-1, next.TotalCount);
        Assert.Equal(1, _computations);
    }

    private Task<RequestsSummaryDto> Compute(CancellationToken _) =>
        Task.FromResult(Summary(Interlocked.Increment(ref _computations)));

    private static RequestsSummaryDto Summary(int totalCount) =>
        new(totalCount, 0, [], [], DateTime.UtcNow);
}
