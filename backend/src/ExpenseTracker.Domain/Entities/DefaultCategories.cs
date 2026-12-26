namespace ExpenseTracker.Domain.Entities;

// The starting set every new user receives, in this order.
public static class DefaultCategories
{
    public static readonly IReadOnlyList<string> Names =
    [
        "Food", "Transportation", "Shopping", "Entertainment", "Bills & Utilities",
        "Healthcare", "Education", "Rent", "Travel", "Other"
    ];

    // Upper bound per user: keeps the lists usable and stops runaway creation.
    public const int MaxPerUser = 50;
    public const int MaxNameLength = 100;
}
