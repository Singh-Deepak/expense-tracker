using ExpenseTracker.Application.Categories;
using ExpenseTracker.Application.Common;
using ExpenseTracker.Domain.Entities;
using ExpenseTracker.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.Infrastructure.Expenses;

public class CategoryService(AppDbContext db, ICurrentUser currentUser) : ICategoryService
{
    // Creates a user's starting categories. Used at registration, and as a safety net for users who have none.
    public static IEnumerable<Category> CreateDefaults(Guid userId) =>
        DefaultCategories.Names.Select((name, index) => new Category { UserId = userId, Name = name, SortOrder = index });

    public async Task<IReadOnlyList<CategoryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;

        if (!await db.Categories.AnyAsync(c => c.UserId == userId, cancellationToken))
        {
            db.Categories.AddRange(CreateDefaults(userId));
            await db.SaveChangesAsync(cancellationToken);
        }

        return await ListAsync(userId, cancellationToken);
    }

    public async Task<CategoryDto> CreateAsync(CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var name = request.Name.Trim();

        var existing = await db.Categories.Where(c => c.UserId == userId).Select(c => new { c.Name, c.SortOrder }).ToListAsync(cancellationToken);
        if (existing.Count >= DefaultCategories.MaxPerUser)
            throw NameError($"You can have at most {DefaultCategories.MaxPerUser} categories.");
        if (existing.Any(c => SameName(c.Name, name)))
            throw NameError("You already have a category with this name.");

        var category = new Category
        {
            UserId = userId,
            Name = name,
            SortOrder = existing.Count == 0 ? 0 : existing.Max(c => c.SortOrder) + 1
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);

        return new CategoryDto(category.Id, category.Name, category.SortOrder, 0);
    }

    public async Task<CategoryDto> UpdateAsync(int id, CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var name = request.Name.Trim();

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken)
            ?? throw CategoryNotFound();

        var others = await db.Categories.Where(c => c.UserId == userId && c.Id != id).Select(c => c.Name).ToListAsync(cancellationToken);
        if (others.Any(other => SameName(other, name)))
            throw NameError("You already have a category with this name.");

        category.Name = name;
        await db.SaveChangesAsync(cancellationToken);

        var expenseCount = await db.Expenses.CountAsync(e => e.CategoryId == id && e.UserId == userId, cancellationToken);
        return new CategoryDto(category.Id, category.Name, category.SortOrder, expenseCount);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;

        var category = await db.Categories.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId, cancellationToken)
            ?? throw CategoryNotFound();

        var expenseCount = await db.Expenses.CountAsync(e => e.CategoryId == id && e.UserId == userId, cancellationToken);
        if (expenseCount > 0)
        {
            var noun = expenseCount == 1 ? "expense uses" : "expenses use";
            throw new ConflictException($"{expenseCount} {noun} this category. Change or delete those expenses first.");
        }

        // Every expense needs a category, so the user must always keep at least one.
        if (await db.Categories.CountAsync(c => c.UserId == userId, cancellationToken) <= 1)
            throw new ConflictException("You need at least one category.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<CategoryDto>> ReorderAsync(ReorderCategoriesRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId;
        var categories = await db.Categories.Where(c => c.UserId == userId).ToListAsync(cancellationToken);

        // The request must name every one of the user's categories exactly once: nothing missing, nothing foreign.
        if (request.CategoryIds.Count != categories.Count || !categories.Select(c => c.Id).ToHashSet().SetEquals(request.CategoryIds))
        {
            throw new AppValidationException(new Dictionary<string, string[]>
            {
                ["categoryIds"] = ["The list must contain each of your categories exactly once."]
            });
        }

        var position = request.CategoryIds.Select((id, index) => (id, index)).ToDictionary(x => x.id, x => x.index);
        foreach (var category in categories)
            category.SortOrder = position[category.Id];

        await db.SaveChangesAsync(cancellationToken);
        return await ListAsync(userId, cancellationToken);
    }

    private async Task<IReadOnlyList<CategoryDto>> ListAsync(Guid userId, CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Id)
            .Select(c => new CategoryDto(c.Id, c.Name, c.SortOrder, c.Expenses.Count))
            .ToListAsync(cancellationToken);

    private static bool SameName(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static AppValidationException NameError(string message) =>
        new(new Dictionary<string, string[]> { ["name"] = [message] });

    // The same error for "does not exist" and "belongs to someone else", so ids cannot be probed.
    private static NotFoundException CategoryNotFound() => new("Category not found.");
}
