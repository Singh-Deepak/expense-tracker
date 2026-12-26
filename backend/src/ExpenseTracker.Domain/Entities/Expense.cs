using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.Domain.Entities;

public class Expense
{
    public Guid ExpenseId { get; set; }

    // Owner of the expense. Every query must filter on this to keep user data isolated.
    public Guid UserId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public decimal Amount { get; set; }

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;

    // Date only: a calendar day has no time zone, which keeps monthly filtering exact.
    public DateOnly ExpenseDate { get; set; }

    public PaymentMethod PaymentMethod { get; set; }
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
