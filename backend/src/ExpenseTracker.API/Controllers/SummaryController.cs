using ExpenseTracker.Application.Summary;
using Microsoft.AspNetCore.Mvc;

namespace ExpenseTracker.API.Controllers;

// Requires a logged-in user; every figure is computed from that user's own expenses.
[ApiController]
[Route("api/summary")]
public class SummaryController(ISummaryService summaries) : ControllerBase
{
    [HttpGet("monthly")]
    [ProducesResponseType<MonthlySummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MonthlySummaryDto>> Monthly([FromQuery] MonthSummaryQuery query, CancellationToken cancellationToken) =>
        await summaries.GetMonthlyAsync(query, cancellationToken);

    [HttpGet("yearly")]
    [ProducesResponseType<YearlySummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<YearlySummaryDto>> Yearly([FromQuery] YearSummaryQuery query, CancellationToken cancellationToken) =>
        await summaries.GetYearlyAsync(query, cancellationToken);
}
