namespace ExpenseTracker.Application.Categories;

// Every operation is scoped to the authenticated user; other users' categories behave as if they do not exist.
public interface ICategoryService
{
    // In the user's own order. A user who somehow has no categories is given the defaults first.
    Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken cancellationToken = default);
    Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken = default);

    // Fails with a conflict while expenses use the category, or when it is the user's last one.
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CategoryDto>> ReorderAsync(ReorderCategoriesRequest request, CancellationToken cancellationToken = default);
}
