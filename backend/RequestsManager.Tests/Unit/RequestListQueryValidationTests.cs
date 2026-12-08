using System.ComponentModel.DataAnnotations;
using RequestsManager.Api.Dtos;

namespace RequestsManager.Tests.Unit;

/// <summary>
/// בודק את כללי ה-Validation של פרמטרי השליפה ישירות, באותו מנגנון (DataAnnotations)
/// ש-ASP.NET מפעיל לפני הכניסה ל-Controller.
/// </summary>
public class RequestListQueryValidationTests
{
    [Fact]
    public void Defaults_AreValid() =>
        Assert.Empty(Validate(new RequestListQuery()));

    [Theory]
    [InlineData(0, 20, nameof(RequestListQuery.Page))]
    [InlineData(RequestListQuery.MaxPage + 1, 20, nameof(RequestListQuery.Page))]
    [InlineData(1, 0, nameof(RequestListQuery.PageSize))]
    [InlineData(1, RequestListQuery.MaxPageSize + 1, nameof(RequestListQuery.PageSize))]
    public void PagingOutOfRange_IsRejected(int page, int pageSize, string invalidMember)
    {
        var errors = Validate(new RequestListQuery { Page = page, PageSize = pageSize });

        Assert.Contains(errors, e => e.MemberNames.Contains(invalidMember));
    }

    [Fact]
    public void SearchLongerThan100Characters_IsRejected()
    {
        var errors = Validate(new RequestListQuery { Search = new string('a', 101) });

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RequestListQuery.Search)));
    }

    [Theory]
    [InlineData("2026-05-01T00:00:00Z", "2026-01-01T00:00:00Z")] // הפוך
    [InlineData("2026-05-01T00:00:00Z", "2026-05-01T00:00:00Z")] // טווח ריק: [x, x)
    public void CreatedFromNotBeforeCreatedTo_IsRejected(string from, string to)
    {
        var errors = Validate(new RequestListQuery
        {
            CreatedFrom = DateTimeOffset.Parse(from),
            CreatedTo = DateTimeOffset.Parse(to)
        });

        Assert.Contains(errors, e => e.MemberNames.Contains(nameof(RequestListQuery.CreatedFrom)));
    }

    private static List<ValidationResult> Validate(RequestListQuery query)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(query, new ValidationContext(query), results, validateAllProperties: true);
        return results;
    }
}
