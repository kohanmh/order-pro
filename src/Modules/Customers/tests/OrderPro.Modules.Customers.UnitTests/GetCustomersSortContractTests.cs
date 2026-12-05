using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Domain.Customers;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class GetCustomersSortContractTests
{
    [Fact]
    public void Empty_sort_defaults_to_created_at_descending()
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort(null, null);

        Assert.True(sort.IsSuccess);
        Assert.Equal("createdAt", sort.Value.SortKey);
        Assert.True(sort.Value.SortDescending);
    }

    [Fact]
    public void Name_sort_defaults_to_ascending_when_direction_omitted()
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort("name", null);

        Assert.True(sort.IsSuccess);
        Assert.Equal("name", sort.Value.SortKey);
        Assert.False(sort.Value.SortDescending);
    }

    [Theory]
    [InlineData("asc", false)]
    [InlineData("DESC", true)]
    public void Name_sort_honors_explicit_direction(string direction, bool descending)
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort("name", direction);

        Assert.True(sort.IsSuccess);
        Assert.Equal("name", sort.Value.SortKey);
        Assert.Equal(descending, sort.Value.SortDescending);
    }

    [Fact]
    public void Invalid_sort_field_is_rejected()
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort("priority", "asc");

        Assert.True(sort.IsFailure);
        Assert.Equal(CustomerErrors.InvalidSortField.Code, sort.Error.Code);
    }

    [Fact]
    public void Invalid_sort_direction_is_rejected_even_without_sort_by()
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort(null, "invalid");

        Assert.True(sort.IsFailure);
        Assert.Equal(CustomerErrors.InvalidSortDirection.Code, sort.Error.Code);
    }

    [Fact]
    public void Explicit_direction_without_sort_by_applies_to_created_at()
    {
        Result<(string SortKey, bool SortDescending)> sort = GetCustomersQueryHandler.ResolveSort("", "asc");

        Assert.True(sort.IsSuccess);
        Assert.Equal("createdAt", sort.Value.SortKey);
        Assert.False(sort.Value.SortDescending);
    }
}
