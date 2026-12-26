using FluentValidation;

namespace ExpenseTracker.Application.Expenses;

public class ExpenseRequestValidator : AbstractValidator<ExpenseRequest>
{
    public ExpenseRequestValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than 0.")
            .PrecisionScale(12, 2, ignoreTrailingZeros: true)
            .WithMessage("Amount can have at most 10 digits before and 2 after the decimal point.");

        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Choose a category.");
        RuleFor(x => x.PaymentMethod).IsInEnum();

        RuleFor(x => x.ExpenseDate)
            .Must(d => d >= new DateOnly(2000, 1, 1))
            .WithMessage("Enter a valid date.")
            .Must(d => d <= DateOnly.FromDateTime(DateTime.UtcNow).AddYears(1))
            .WithMessage("Date cannot be more than a year in the future.");
    }
}

// Rules for the filter/sort part of any expense listing (the paged list and the export).
public abstract class ExpenseFilterValidator<T> : AbstractValidator<T> where T : ExpenseFilter
{
    private static readonly string[] SortFields = [ExpenseSort.Date, ExpenseSort.Amount];
    private static readonly string[] SortDirections = [ExpenseSort.Ascending, ExpenseSort.Descending];

    protected ExpenseFilterValidator()
    {
        RuleFor(x => x.Search).MaximumLength(150);
        RuleFor(x => x.SortBy).Must(s => SortFields.Contains(s)).WithMessage("Sort by 'date' or 'amount'.");
        RuleFor(x => x.SortDirection).Must(s => SortDirections.Contains(s)).WithMessage("Sort direction must be 'asc' or 'desc'.");
        RuleFor(x => x.DateTo)
            .GreaterThanOrEqualTo(x => x.DateFrom)
            .When(x => x.DateFrom.HasValue && x.DateTo.HasValue)
            .WithMessage("End date must be on or after the start date.");
    }
}

public class ExpenseQueryValidator : ExpenseFilterValidator<ExpenseQuery>
{
    public ExpenseQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100);
    }
}

public class MonthlyQueryValidator : AbstractValidator<MonthlyQuery>
{
    public MonthlyQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(2000, 2100).WithMessage("Year must be between 2000 and 2100.");
        RuleFor(x => x.Month).InclusiveBetween(1, 12).WithMessage("Month must be between 1 and 12.");
        RuleFor(x => x.CategoryId).GreaterThan(0).When(x => x.CategoryId.HasValue);
    }
}
