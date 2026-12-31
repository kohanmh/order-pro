using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetAllOrderMethods;
using OrderPro.Modules.Ordering.Application.Methods.Queries.GetOrderMethods;
using OrderPro.Modules.Ordering.Application.Carts.Queries.GetCarts;
using OrderPro.Modules.Ordering.Application.Deliveries.Queries.GetDriverDeliveries;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceCarts;
using OrderPro.Modules.Ordering.Application.Intelligence.Queries.GetIntelligenceOrders;

namespace OrderPro.Modules.Ordering.UnitTests.Admin;

public sealed class GetOrderMethodsSearchSqlTests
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
            nameof(GetOrderMethodsQuery.SearchTerm),
            typeof(GetOrderMethodsQuery).GetProperties().Select(property => property.Name));
    }

    [Fact]
    public void Handler_searches_code_name_description_and_id()
    {
        string source = HandlerSource();

        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("PagingNormalizer.Normalize", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("m.[Code] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.[Name] LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(m.[Description], N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), m.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.Code LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("m.Name LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(m.Description, N'') LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), m.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("@ActiveOnly = 0 OR m.[IsActive] = 1", source, StringComparison.Ordinal);
        Assert.Contains("@ActiveOnly = 0 OR m.IsActive = 1", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Method_lookup_searches_with_existing_filters()
    {
        string methods = ReadHandler("Methods", "Queries", "GetAllOrderMethods", "GetAllOrderMethodsQueryHandler.cs");
        Assert.Contains(nameof(GetAllOrderMethodsQuery.SearchTerm), typeof(GetAllOrderMethodsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains("m.[IsActive]=1", methods, StringComparison.Ordinal);
        Assert.Contains("LOWER(m.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", methods, StringComparison.Ordinal);
    }

    [Fact]
    public void Cart_driver_and_intelligence_search_keep_existing_filters()
    {
        Assert.Contains(nameof(GetCartsQuery.SearchTerm), typeof(GetCartsQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(nameof(GetDriverDeliveriesQuery.SearchTerm), typeof(GetDriverDeliveriesQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(nameof(GetIntelligenceOrdersQuery.SearchTerm), typeof(GetIntelligenceOrdersQuery).GetProperties().Select(property => property.Name));
        Assert.Contains(nameof(GetIntelligenceCartsQuery.SearchTerm), typeof(GetIntelligenceCartsQuery).GetProperties().Select(property => property.Name));

        string carts = ReadHandler("Carts", "Queries", "GetCarts", "GetCartsQueryHandler.cs");
        string deliveries = ReadHandler("Deliveries", "Queries", "GetDriverDeliveries", "GetDriverDeliveriesQueryHandler.cs");
        string orders = ReadHandler("Intelligence", "Queries", "GetIntelligenceOrders", "GetIntelligenceOrdersQueryHandler.cs");
        string intelligenceCarts = ReadHandler("Intelligence", "Queries", "GetIntelligenceCarts", "GetIntelligenceCartsQueryHandler.cs");

        Assert.Contains("c.[UserId] = @ActorUserId", carts, StringComparison.Ordinal);
        Assert.Contains("c.[StoreId] = @StoreId", carts, StringComparison.Ordinal);
        Assert.Contains("item.Product.Name.Contains(term", carts, StringComparison.Ordinal);
        Assert.Contains("branch.VendorName.Contains(term", carts, StringComparison.Ordinal);
        Assert.Contains("term.Length == 0", carts, StringComparison.Ordinal);

        Assert.Contains("a.[DriverId] = @DriverId", deliveries, StringComparison.Ordinal);
        Assert.Contains("OrderingStatusDisplay.Delivery(row.Status)", deliveries, StringComparison.Ordinal);
        Assert.Contains("gift.Name.Contains(term", deliveries, StringComparison.Ordinal);

        Assert.Contains("@CustomerId IS NULL OR o.[CustomerId] = @CustomerId", orders, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (500)", orders, StringComparison.Ordinal);
        Assert.Contains("@HasStatusMatch = 1 AND o.[Status] IN @StatusMatches", orders, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), l.[ProductId]) LIKE N'%' + @Search + N'%'", orders, StringComparison.Ordinal);

        Assert.Contains("@CustomerId IS NULL OR c.[CustomerId] = @CustomerId", intelligenceCarts, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (500)", intelligenceCarts, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", intelligenceCarts, StringComparison.Ordinal);
    }

    private static string HandlerSource() =>
        ReadHandler(
            "Methods",
            "Queries",
            "GetOrderMethods",
            "GetOrderMethodsQueryHandler.cs");

    internal static string ReadHandler(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string queryName = Path.GetFileNameWithoutExtension(relativeParts[^1]).Replace("QueryHandler", string.Empty, StringComparison.Ordinal);
                string repoDirectory = Path.Combine(dir.FullName, "src", "Modules", "Ordering", "src", "OrderPro.Modules.Ordering.Infrastructure", relativeParts[0], "Queries");
                string pattern = queryName switch
                {
                    "GetAllOrderMethods" => "OrderMethodQueryRepository.cs",
                    "GetIntelligenceOrders" => "*QueryRepository.GetIntelligenceOrders*Async.cs",
                    "GetShipments" => "ShipmentsQueryRepository.Shipments.cs",
                    "GetDeliveryRoutes" => "RoutingQueryRepository.Routes.cs",
                    _ => $"*QueryRepository.{queryName}.cs"
                };
                string[] files = Directory.GetFiles(repoDirectory, pattern);
                Assert.NotEmpty(files);
                return File.ReadAllText(candidate) + Environment.NewLine + string.Join(Environment.NewLine, files.Select(File.ReadAllText));
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
