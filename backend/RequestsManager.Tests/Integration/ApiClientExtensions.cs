using System.Net.Http.Json;
using System.Text.Json;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Integration;

/// <summary>קריאות API חוזרות בבדיקות, כדי שכל בדיקה תתמקד בתרחיש שלה.</summary>
internal static class ApiClientExtensions
{
    public static async Task<T> ReadJsonAsync<T>(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<T>(ApiFactory.Json))!;

    /// <summary>ProblemDetails נקרא כ-JSON גולמי, כדי לבדוק בדיוק את מה שהלקוח מקבל.</summary>
    public static async Task<JsonElement> ReadProblemAsync(this HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>())!;

    public static async Task<PagedResult<RequestDto>> GetPageAsync(this HttpClient client, string queryString)
    {
        var response = await client.GetAsync($"/api/requests?{queryString}");
        response.EnsureSuccessStatusCode();
        return await response.ReadJsonAsync<PagedResult<RequestDto>>();
    }

    public static async Task<RequestDto> FirstWithStatusAsync(this HttpClient client, RequestStatus status, int skip = 0)
    {
        var page = await client.GetPageAsync($"status={status}&pageSize=1&page={skip + 1}");
        return Assert.Single(page.Items);
    }

    public static Task<HttpResponseMessage> PatchStatusAsync(
        this HttpClient client, int id, RequestStatus newStatus, int version, string changedBy = "בודק אוטומטי") =>
        client.PatchAsJsonAsync($"/api/requests/{id}/status", new { newStatus, version, changedBy }, ApiFactory.Json);
}
