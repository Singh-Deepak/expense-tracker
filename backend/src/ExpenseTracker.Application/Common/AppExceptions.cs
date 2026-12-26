namespace ExpenseTracker.Application.Common;

public abstract class AppException(string message) : Exception(message);

public class ConflictException(string message) : AppException(message);

public class UnauthorizedException(string message) : AppException(message);

public class NotFoundException(string message) : AppException(message);

public class AppValidationException(IDictionary<string, string[]> errors) : AppException("One or more validation errors occurred.")
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}
