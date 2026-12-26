namespace ExpenseTracker.Application.Categories;

// ExpenseCount tells the UI whether a category can be deleted (only unused ones can).
public record CategoryDto(int Id, string Name, int SortOrder, int ExpenseCount);

public record CategoryRequest(string Name);

// The complete list of the user's category ids, in the order they should appear.
public record ReorderCategoriesRequest(IReadOnlyList<int> CategoryIds);
