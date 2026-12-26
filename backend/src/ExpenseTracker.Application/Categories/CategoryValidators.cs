using ExpenseTracker.Domain.Entities;
using FluentValidation;

namespace ExpenseTracker.Application.Categories;

public class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Enter a category name.")
            .Must(name => string.IsNullOrWhiteSpace(name) || name.Trim().Length <= DefaultCategories.MaxNameLength)
            .WithMessage($"Category names can have at most {DefaultCategories.MaxNameLength} characters.");
    }
}

public class ReorderCategoriesRequestValidator : AbstractValidator<ReorderCategoriesRequest>
{
    public ReorderCategoriesRequestValidator()
    {
        RuleFor(x => x.CategoryIds).NotEmpty().WithMessage("Send the full list of category ids.");
        RuleFor(x => x.CategoryIds)
            .Must(ids => ids is null || ids.Distinct().Count() == ids.Count)
            .WithMessage("Each category can appear only once.");
    }
}
