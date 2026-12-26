using ExpenseTracker.API.Extensions;
using ExpenseTracker.Application.Expenses;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace ExpenseTracker.API.Controllers;

// Requires a logged-in user (fallback policy). The user is taken from the token, never from the request.
[ApiController]
[Route("api/expenses")]
public class ExpensesController(IExpenseService expenses) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResult<ExpenseDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PagedResult<ExpenseDto>>> GetAll([FromQuery] ExpenseQuery query, CancellationToken cancellationToken) =>
        await expenses.GetPagedAsync(query, cancellationToken);

    // The literal "export" segment never collides with {id:guid}. Heavier than a normal read, so it has its own limit.
    [HttpGet("export")]
    [EnableRateLimiting(RateLimitingExtensions.ExportPolicy)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Export([FromQuery] ExpenseExportQuery query, [FromServices] IExpenseExportService exporter, CancellationToken cancellationToken)
    {
        var file = await exporter.ExportAsync(query, cancellationToken);
        return File(file.Content, file.ContentType, file.FileName);
    }

    // Declared before {id:guid}; the literal segment and the guid constraint keep the two routes apart.
    [HttpGet("monthly")]
    [ProducesResponseType<MonthlyExpensesDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<MonthlyExpensesDto>> GetMonthly([FromQuery] MonthlyQuery query, CancellationToken cancellationToken) =>
        await expenses.GetMonthlyAsync(query, cancellationToken);

    [HttpGet("{id:guid}")]
    [ProducesResponseType<ExpenseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> GetById(Guid id, CancellationToken cancellationToken) =>
        await expenses.GetByIdAsync(id, cancellationToken);

    [HttpPost]
    [ProducesResponseType<ExpenseDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ExpenseDto>> Create(ExpenseRequest request, CancellationToken cancellationToken)
    {
        var created = await expenses.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = created.ExpenseId }, created);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType<ExpenseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ExpenseDto>> Update(Guid id, ExpenseRequest request, CancellationToken cancellationToken) =>
        await expenses.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        await expenses.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
