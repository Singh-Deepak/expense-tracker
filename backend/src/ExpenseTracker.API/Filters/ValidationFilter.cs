using ExpenseTracker.Application.Common;
using FluentValidation;
using Microsoft.AspNetCore.Mvc.Filters;

namespace ExpenseTracker.API.Filters;

// Runs the FluentValidation validator (if one exists) for every action argument, so controllers stay free of validation code.
public class ValidationFilter : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var errors = new Dictionary<string, string[]>();

        foreach (var argument in context.ActionArguments.Values.Where(a => a is not null))
        {
            var validatorType = typeof(IValidator<>).MakeGenericType(argument!.GetType());
            if (context.HttpContext.RequestServices.GetService(validatorType) is not IValidator validator)
                continue;

            var result = await validator.ValidateAsync(new ValidationContext<object>(argument));
            foreach (var group in result.Errors.GroupBy(e => e.PropertyName))
                errors[ToCamelCase(group.Key)] = group.Select(e => e.ErrorMessage).ToArray();
        }

        if (errors.Count > 0)
            throw new AppValidationException(errors);

        await next();
    }

    // Error keys must match the JSON property names the client sends (camelCase).
    private static string ToCamelCase(string name) =>
        string.IsNullOrEmpty(name) ? name : char.ToLowerInvariant(name[0]) + name[1..];
}
