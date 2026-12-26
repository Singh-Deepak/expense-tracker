using ExpenseTracker.Application.Categories;

namespace ExpenseTracker.UnitTests;

public class CategoryValidatorTests
{
    private readonly CategoryRequestValidator _request = new();
    private readonly ReorderCategoriesRequestValidator _reorder = new();

    [Theory]
    [InlineData("Pets")]
    [InlineData("Bills & Utilities")]
    public void Name_WithText_IsValid(string name) => Assert.True(_request.Validate(new CategoryRequest(name)).IsValid);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Name_Blank_IsInvalid(string name) => Assert.False(_request.Validate(new CategoryRequest(name)).IsValid);

    [Fact]
    public void Name_IsMeasuredAfterTrimming()
    {
        Assert.True(_request.Validate(new CategoryRequest("  " + new string('x', 100) + "  ")).IsValid);
        Assert.False(_request.Validate(new CategoryRequest(new string('x', 101))).IsValid);
    }

    [Fact]
    public void Reorder_WithUniqueIds_IsValid() => Assert.True(_reorder.Validate(new ReorderCategoriesRequest([3, 1, 2])).IsValid);

    [Fact]
    public void Reorder_WithDuplicateIds_IsInvalid() => Assert.False(_reorder.Validate(new ReorderCategoriesRequest([1, 2, 1])).IsValid);

    [Fact]
    public void Reorder_WithNoIds_IsInvalid() => Assert.False(_reorder.Validate(new ReorderCategoriesRequest([])).IsValid);
}
