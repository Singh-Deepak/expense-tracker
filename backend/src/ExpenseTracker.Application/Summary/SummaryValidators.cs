using FluentValidation;

namespace ExpenseTracker.Application.Summary;

public class MonthSummaryQueryValidator : AbstractValidator<MonthSummaryQuery>
{
    public MonthSummaryQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(2000, 2100).WithMessage("Year must be between 2000 and 2100.");
        RuleFor(x => x.Month).InclusiveBetween(1, 12).WithMessage("Month must be between 1 and 12.");
    }
}

public class YearSummaryQueryValidator : AbstractValidator<YearSummaryQuery>
{
    public YearSummaryQueryValidator()
    {
        RuleFor(x => x.Year).InclusiveBetween(2000, 2100).WithMessage("Year must be between 2000 and 2100.");
    }
}
