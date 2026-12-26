namespace ExpenseTracker.Domain.Entities;

// Every category belongs to exactly one user. New users start with their own copy of the defaults
// (see DefaultCategories) and can then rename, add, delete and reorder them freely.
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid UserId { get; set; }

    // Position in the user's own ordering (lowest first). Gaps are fine; only the relative order matters.
    public int SortOrder { get; set; }

    public ICollection<Expense> Expenses { get; set; } = [];
}
