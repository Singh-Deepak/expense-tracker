using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.Application.Expenses;

public record ExpenseDto(
    Guid ExpenseId,
    string Title,
    string? Description,
    decimal Amount,
    int CategoryId,
    string CategoryName,
    DateOnly ExpenseDate,
    PaymentMethod PaymentMethod,
    string? Notes,
    DateTime CreatedAt,
    DateTime UpdatedAt);

// Used for both create (POST) and full update (PUT). The owner is never part of the request: it comes from the token.
public record ExpenseRequest(
    string Title,
    string? Description,
    decimal Amount,
    int CategoryId,
    DateOnly ExpenseDate,
    PaymentMethod PaymentMethod,
    string? Notes);

public static class ExpenseSort
{
    public const string Date = "date";
    public const string Amount = "amount";
    public const string Ascending = "asc";
    public const string Descending = "desc";
}

// The part of a list request that decides WHICH expenses and in WHAT order. Shared by the paged list and the export,
// so an export always contains exactly what the matching list would show.
public class ExpenseFilter
{
    public string? Search { get; set; }
    public int? CategoryId { get; set; }
    public DateOnly? DateFrom { get; set; }
    public DateOnly? DateTo { get; set; }
    public string SortBy { get; set; } = ExpenseSort.Date;
    public string SortDirection { get; set; } = ExpenseSort.Descending;
}

public class ExpenseQuery : ExpenseFilter
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 10;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
}
