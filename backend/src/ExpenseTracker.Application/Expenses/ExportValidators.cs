using FluentValidation;

namespace ExpenseTracker.Application.Expenses;

public class ExpenseExportQueryValidator : ExpenseFilterValidator<ExpenseExportQuery>
{
    public ExpenseExportQueryValidator()
    {
        RuleFor(x => x.Format)
            .Must(f => string.Equals(f, ExpenseExportQuery.Xlsx, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(f, ExpenseExportQuery.Csv, StringComparison.OrdinalIgnoreCase))
            .WithMessage("Format must be 'xlsx' or 'csv'.");
    }
}
