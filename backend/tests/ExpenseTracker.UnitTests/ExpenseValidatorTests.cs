using ExpenseTracker.Application.Expenses;
using ExpenseTracker.Domain.Enums;

namespace ExpenseTracker.UnitTests;

public class ExpenseValidatorTests
{
    private readonly ExpenseRequestValidator _request = new();
    private readonly ExpenseQueryValidator _query = new();

    private static ExpenseRequest Valid() =>
        new("Lunch", null, 12.50m, 1, DateOnly.FromDateTime(DateTime.UtcNow), PaymentMethod.Cash, null);

    [Fact]
    public void Request_WithValidData_IsValid() => Assert.True(_request.Validate(Valid()).IsValid);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.005)]
    [InlineData(100000000000)]
    public void Request_WithBadAmount_IsInvalid(double amount) =>
        Assert.False(_request.Validate(Valid() with { Amount = (decimal)amount }).IsValid);

    [Fact]
    public void Request_WithOverlongTitle_IsInvalid() =>
        Assert.False(_request.Validate(Valid() with { Title = new string('x', 151) }).IsValid);

    [Fact]
    public void Request_WithDefaultOrFarFutureDate_IsInvalid()
    {
        Assert.False(_request.Validate(Valid() with { ExpenseDate = default }).IsValid);
        Assert.False(_request.Validate(Valid() with { ExpenseDate = DateOnly.FromDateTime(DateTime.UtcNow).AddYears(2) }).IsValid);
    }

    [Fact]
    public void Request_WithUndefinedPaymentMethod_IsInvalid() =>
        Assert.False(_request.Validate(Valid() with { PaymentMethod = (PaymentMethod)99 }).IsValid);

    [Fact]
    public void Query_Defaults_AreValid() => Assert.True(_query.Validate(new ExpenseQuery()).IsValid);

    [Theory]
    [InlineData(0, 10)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void Query_WithBadPaging_IsInvalid(int page, int pageSize) =>
        Assert.False(_query.Validate(new ExpenseQuery { Page = page, PageSize = pageSize }).IsValid);

    [Fact]
    public void Query_WithReversedDateRange_IsInvalid() =>
        Assert.False(_query.Validate(new ExpenseQuery { DateFrom = new DateOnly(2026, 3, 10), DateTo = new DateOnly(2026, 3, 1) }).IsValid);
}
