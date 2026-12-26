using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Admin.Queries.GetAdminReturns;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetAdminReturnsSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 1, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Query_contract_exposes_SearchTerm()
    {
        Assert.Contains(
            nameof(GetAdminReturnsQuery.SearchTerm),
            typeof(GetAdminReturnsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_resolves_customer_ids_and_keeps_existing_filters()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("SearchCustomerIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(r.Status, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ReturnRequestStatusesMatching(search)", source, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND r.Status IN @Statuses", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), r.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@HasCustomerMatch = 1 AND r.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("@OrderId IS NULL OR r.OrderId = @OrderId", source, StringComparison.Ordinal);
        Assert.Contains("@Status IS NULL OR r.Status = @Status", source, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (@Limit)", source, StringComparison.Ordinal);
        Assert.Contains("ORDER BY r.CreatedAtUtc DESC, r.Id DESC", source, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        GetOrderMethodsSearchSqlTests.ReadHandler(
            "Admin",
            "Queries",
            "GetAdminReturns",
            "GetAdminReturnsQueryHandler.cs");
}
