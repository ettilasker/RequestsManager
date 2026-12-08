using Microsoft.AspNetCore.Mvc;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;
using RequestsManager.Api.Services;

namespace RequestsManager.Api.Controllers;

/// <summary>
/// שכבת HTTP בלבד: קלט ⇒ Service ⇒ קוד סטטוס.
/// [ApiController] מחזיר 400 עם ValidationProblemDetails אוטומטית כשה-Validation נכשל.
/// </summary>
[ApiController]
[Route("api/requests")]
public sealed class RequestsController(RequestQueryService queries, RequestStatusService statusService) : ControllerBase
{
    /// <summary>רשימת פניות: סינון משולב, חיפוש, מיון ודפדוף בצד השרת.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RequestDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<RequestDto>>> GetRequests(
        [FromQuery] RequestListQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.GetPageAsync(query, cancellationToken));

    /// <summary>פנייה בודדת.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RequestDto>> GetRequest(int id, CancellationToken cancellationToken)
    {
        var request = await queries.GetByIdAsync(id, cancellationToken);
        return request is null ? RequestNotFound(id) : Ok(request);
    }

    /// <summary>נתונים מסכמים: כמות פניות לפי סטטוס ולפי עדיפות.</summary>
    [HttpGet("summary")]
    [ProducesResponseType<RequestsSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<RequestsSummaryDto>> GetSummary(CancellationToken cancellationToken) =>
        Ok(await queries.GetSummaryAsync(cancellationToken));

    /// <summary>שמות הארגונים והמטפלים הקיימים, לרשימות הבחירה בסינון.</summary>
    [HttpGet("filter-options")]
    [ProducesResponseType<FilterOptionsDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<FilterOptionsDto>> GetFilterOptions(CancellationToken cancellationToken) =>
        Ok(await queries.GetFilterOptionsAsync(cancellationToken));

    /// <summary>חוקי מעבר הסטטוס, כדי שהלקוח יציג רק מעברים מותרים בלי לשכפל את הכללים.</summary>
    [HttpGet("status-transitions")]
    [ProducesResponseType<IReadOnlyList<StatusTransitionDto>>(StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<StatusTransitionDto>> GetStatusTransitions() =>
        Ok(Enum.GetValues<RequestStatus>()
            .Select(s => new StatusTransitionDto(s, StatusTransitions.AllowedFrom(s)))
            .ToList());

    /// <summary>
    /// עדכון סטטוס של פנייה. 404 – לא קיימת; 400 – קלט או מעבר לא חוקי;
    /// 409 – הפנייה השתנתה מאז שהלקוח קרא אותה (ה-Version לא תואם). התשובה כוללת את המצב העדכני.
    /// </summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<RequestDto>> UpdateStatus(
        int id, UpdateStatusRequest body, CancellationToken cancellationToken)
    {
        var results = await statusService.ChangeStatusAsync(
            [new RequestStatusService.StatusChangeItem(id, body.Version)],
            body.NewStatus!.Value, body.ChangedBy!.Trim(), cancellationToken);
        var result = results.Single();

        switch (result.Outcome)
        {
            case StatusChangeOutcome.Updated:
                return Ok(result.Request);

            case StatusChangeOutcome.NotFound:
                return RequestNotFound(id);

            case StatusChangeOutcome.InvalidTransition:
                ModelState.AddModelError(nameof(UpdateStatusRequest.NewStatus), result.Message!);
                return ValidationProblem(ModelState);

            case StatusChangeOutcome.Conflict:
                var conflict = ProblemDetailsFactory.CreateProblemDetails(
                    HttpContext, StatusCodes.Status409Conflict, title: "Concurrency conflict", detail: result.Message);
                conflict.Extensions["current"] = result.Request; // המצב העדכני, כדי שהלקוח יציג אותו בלי בקשה נוספת
                return Conflict(conflict);

            default:
                throw new InvalidOperationException($"Unexpected outcome {result.Outcome}.");
        }
    }

    /// <summary>
    /// עדכון סטטוס של עד 100 פניות. Partial Success: תמיד 200 כשהבקשה עצמה תקינה,
    /// עם תוצאה נפרדת לכל פנייה (Updated / NotFound / Conflict / InvalidTransition).
    /// </summary>
    [HttpPost("bulk-status")]
    [ProducesResponseType<BulkUpdateStatusResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkUpdateStatusResponse>> BulkUpdateStatus(
        BulkUpdateStatusRequest body, CancellationToken cancellationToken)
    {
        var items = body.Items!.Select(i => new RequestStatusService.StatusChangeItem(i.Id, i.Version)).ToList();
        var results = await statusService.ChangeStatusAsync(
            items, body.NewStatus!.Value, body.ChangedBy!.Trim(), cancellationToken);

        var updated = results.Count(r => r.Outcome == StatusChangeOutcome.Updated);
        return Ok(new BulkUpdateStatusResponse(results.Count, updated, results.Count - updated, results));
    }

    /// <summary>היסטוריית שינויי הסטטוס של פנייה (Audit), מהחדש לישן.</summary>
    [HttpGet("{id:int}/history")]
    [ProducesResponseType<IReadOnlyList<RequestStatusChangeDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<RequestStatusChangeDto>>> GetHistory(int id, CancellationToken cancellationToken)
    {
        var history = await queries.GetHistoryAsync(id, cancellationToken);
        return history is null ? RequestNotFound(id) : Ok(history);
    }

    private ObjectResult RequestNotFound(int id) => Problem(
        statusCode: StatusCodes.Status404NotFound,
        title: "Request not found",
        detail: $"Request {id} does not exist.");
}
