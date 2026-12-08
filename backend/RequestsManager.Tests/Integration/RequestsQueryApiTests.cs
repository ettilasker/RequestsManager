using System.Net;
using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Integration;

/// <summary>
/// שליפה, סינון, מיון ודפדוף: API + DB אמיתי. הבדיקות קוראות בלבד, ולכן חולקות מופע API אחד.
/// התוצאות מאומתות מול ספירה ישירה ב-DB, ולא מול מספרים קבועים בקוד.
/// </summary>
public class RequestsQueryApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task CombinedFilters_ReturnOnlyMatchingItems_SortedAsRequested_WithCorrectTotal()
    {
        var page = await _client.GetPageAsync(
            "status=New&status=InProgress&priority=High&sortBy=createdAt&sortDirection=asc&pageSize=100");

        Assert.NotEmpty(page.Items);
        Assert.All(page.Items, r =>
        {
            Assert.Contains(r.Status, new[] { RequestStatus.New, RequestStatus.InProgress });
            Assert.Equal(RequestPriority.High, r.Priority);
        });
        Assert.Equal(page.Items.OrderBy(r => r.CreatedAt).ThenBy(r => r.Id).Select(r => r.Id), page.Items.Select(r => r.Id));

        var expectedTotal = await factory.QueryDbAsync(db => db.Requests.CountAsync(r =>
            (r.Status == RequestStatus.New || r.Status == RequestStatus.InProgress) && r.Priority == RequestPriority.High));
        Assert.Equal(expectedTotal, page.TotalCount);
    }

    [Theory]
    [InlineData("גליל")]  // מופיע רק בשמות ארגונים
    [InlineData("דחוף")]  // מופיע רק בכותרות
    public async Task Search_MatchesTitleOrOrganizationName(string term)
    {
        var page = await _client.GetPageAsync($"search={Uri.EscapeDataString(term)}&pageSize=100");

        Assert.All(page.Items, r => Assert.True(r.Title.Contains(term) || r.OrganizationName.Contains(term)));
        var expectedTotal = await factory.QueryDbAsync(db =>
            db.Requests.CountAsync(r => r.Title.Contains(term) || r.OrganizationName.Contains(term)));
        Assert.Equal(expectedTotal, page.TotalCount);
        Assert.True(expectedTotal > 0);
    }

    [Fact]
    public async Task SearchWithWildcardCharacter_IsTreatedAsLiteralText()
    {
        // בלי Escape, "%" היה מתפרש כ"כל דבר" ומחזיר את כל הטבלה.
        var page = await _client.GetPageAsync("search=%25");

        Assert.Equal(0, page.TotalCount);
    }

    [Fact]
    public async Task Paging_ByFieldWithManyTies_IsStable_PagesDoNotOverlap()
    {
        // ל-Priority יש 3 ערכים בלבד ⇒ הרבה שורות עם ערך זהה. המפתח המשני (Id) מבטיח סדר יציב.
        var first = await _client.GetPageAsync("sortBy=priority&pageSize=50&page=1");
        var second = await _client.GetPageAsync("sortBy=priority&pageSize=50&page=2");

        Assert.Equal(50, first.Items.Count);
        Assert.Empty(first.Items.Select(r => r.Id).Intersect(second.Items.Select(r => r.Id)));
        Assert.Equal(ApiFactory.SeedCount, first.TotalCount);
    }

    [Theory]
    [InlineData("pageSize=101", "PageSize")]
    [InlineData("page=0", "Page")]
    [InlineData("status=Deleted", "Status")]
    [InlineData("sortBy=password", "SortBy")]
    [InlineData("createdFrom=2026-05-01&createdTo=2026-01-01", "CreatedFrom")]
    public async Task InvalidParameters_Return400_WithErrorOnTheOffendingField(string query, string field)
    {
        var response = await _client.GetAsync($"/api/requests?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var problem = await response.ReadProblemAsync();
        Assert.True(problem.GetProperty("errors").TryGetProperty(field, out _), $"Expected a validation error for '{field}'.");
    }

    [Fact]
    public async Task FilterOptions_ReturnDistinctSortedValues_ThatMatchTheData()
    {
        var options = await (await _client.GetAsync("/api/requests/filter-options")).ReadJsonAsync<FilterOptionsDto>();

        var expectedOrganizations = await factory.QueryDbAsync(db => db.Requests.Select(r => r.OrganizationName).Distinct().CountAsync());
        Assert.Equal(expectedOrganizations, options.Organizations.Count);
        Assert.Equal(options.Organizations.Order(StringComparer.Ordinal), options.Organizations);
        Assert.DoesNotContain(null, options.Assignees);
        Assert.Equal(options.Assignees.Distinct().Count(), options.Assignees.Count);

        // ערך מהרשימה עובד כסינון בהתאמה מדויקת.
        var page = await _client.GetPageAsync($"organizationName={Uri.EscapeDataString(options.Organizations[0])}");
        Assert.All(page.Items, r => Assert.Equal(options.Organizations[0], r.OrganizationName));
    }

    [Fact]
    public async Task UnknownRequest_Returns404ProblemDetails()
    {
        var response = await _client.GetAsync("/api/requests/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.ReadProblemAsync();
        Assert.Equal(404, problem.GetProperty("status").GetInt32());
        Assert.True(problem.TryGetProperty("traceId", out _));
    }
}
