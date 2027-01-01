using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorBranches;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.List;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetAdminStoreVendorBranches;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetMyStores;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetStoreAccessGrants;
using AssignedCustomerCategoriesQuery = OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories.GetCustomerCategoriesQuery;
using AssignedStoreCategoriesQuery = OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories.GetStoreCategoriesQuery;

namespace OrderPro.Modules.Customers.UnitTests;

public sealed class AdminListSearchSqlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Null_empty_and_whitespace_search_normalize_to_no_filter(string? searchTerm)
    {
        (_, _, string term) = PagingNormalizer.Normalize(1, 10, searchTerm);
        Assert.Equal(string.Empty, term);
    }

    [Fact]
    public void Customer_store_credit_and_geo_lists_expose_SearchTerm()
    {
        Assert.Contains(nameof(GetCustomerStoresQuery.SearchTerm), PropertyNames<GetCustomerStoresQuery>());
        Assert.Contains(nameof(GetCustomerCreditLedgerQuery.SearchTerm), PropertyNames<GetCustomerCreditLedgerQuery>());
        Assert.Contains(nameof(GetCustomersQuery.SearchTerm), PropertyNames<GetCustomersQuery>());
        Assert.Contains(nameof(GetCustomersQuery.Name), PropertyNames<GetCustomersQuery>());
        Assert.Contains(nameof(GetCustomersQuery.Code), PropertyNames<GetCustomersQuery>());
        Assert.Contains(nameof(GetAdminStoreVendorBranchesQuery.SearchTerm), PropertyNames<GetAdminStoreVendorBranchesQuery>());
        Assert.Contains(nameof(GetProvincesQuery.SearchTerm), PropertyNames<GetProvincesQuery>());
        Assert.Contains(nameof(GetCitiesQuery.SearchTerm), PropertyNames<GetCitiesQuery>());
    }

    [Fact]
    public void Customer_stores_search_keeps_customer_scope_and_displayed_fields()
    {
        string source = Source("Customers", "Queries", "GetCustomerStores", "GetCustomerStoresQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(1, 1, request.SearchTerm)", source, StringComparison.Ordinal);
        Assert.Contains("WHERE s.CustomerId = @CustomerId", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.Name) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.Code) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(s.Phone) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), s.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("AS BranchCount", source, StringComparison.Ordinal);
        Assert.Contains("FROM [customers].StoreVendorBranches AS svb", source, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Credit_ledger_search_keeps_order_number_filter_and_shared_count()
    {
        string source = Source("Customers", "Queries", "GetCustomerCreditLedger", "GetCustomerCreditLedgerQueryHandler.cs");
        Assert.Contains("request.SearchTerm", source, StringComparison.Ordinal);
        Assert.Contains("@OrderNumber IS NULL", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), l.Id) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.ChangeType LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.Description LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("l.IdempotencyKey LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("c.Name LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("c.Code LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("@ChangeType IS NULL OR l.ChangeType = @ChangeType", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Customers_list_searches_code_as_substring()
    {
        string source = Source("Customers", "Queries", "GetCustomers", "GetCustomersQueryHandler.cs");
        Assert.Contains("LOWER(c.Code) LIKE '%' + LOWER(@Search) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Name) LIKE '%' + LOWER(@Name) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("c.NationalCode = @Name", source, StringComparison.Ordinal);
        Assert.Contains("ISNULL(c.NationalCode, '') AS NationalCode", source, StringComparison.Ordinal);
        Assert.Contains("m.CustomerId IN @CustomerIds", source, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Code) LIKE '%' + LOWER(@Code) + '%'", source, StringComparison.Ordinal);
        Assert.Contains("FROM [customers].StoreVendorBranches AS svb", source, StringComparison.Ordinal);
        Assert.Contains("svb.VendorId = @VendorId", source, StringComparison.Ordinal);
        Assert.Contains("c.NationalCode = @Search", source, StringComparison.Ordinal);
        Assert.Contains("c.EconomicCode = @Search", source, StringComparison.Ordinal);
        Assert.Contains("string.Concat(\"SELECT COUNT(*) \", fromWhere, \";\")", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Store_vendor_branches_search_vendor_names_before_paging()
    {
        string source = Source(
            "Stores",
            "Queries",
            "GetAdminStoreVendorBranches",
            "GetAdminStoreVendorBranchesQueryHandler.cs");
        Assert.Contains("SearchVendorBranchIdsAsync(search", source, StringComparison.Ordinal);
        Assert.Contains("GetVendorsAsync(cancellationToken)", source, StringComparison.Ordinal);
        Assert.Contains("svb.VendorBranchId IN @MatchedBranchIds", source, StringComparison.Ordinal);
        Assert.Contains("svb.VendorId IN @MatchedVendorIds", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Provinces_search_includes_nested_country_name_and_id()
    {
        string source = Source("Geography", "Provinces", "Queries", "GetProvinces", "GetProvincesQueryHandler.cs");
        Assert.Contains("LOWER(ISNULL(c.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Cities_search_includes_nested_province_name_and_id()
    {
        string source = Source("Geography", "Cities", "Queries", "GetCities", "GetCitiesQueryHandler.cs");
        Assert.Contains("LOWER(ISNULL(p.[Name], N'')) LIKE N'%' + LOWER(@Search) + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), p.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(20), c.[Id]) LIKE N'%' + @Search + N'%'", source, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", source, StringComparison.Ordinal);
    }

    [Fact]
    public void Stores_and_categories_use_normalized_search_with_shared_count()
    {
        Assert.Contains(nameof(GetStoresQuery.SearchTerm), PropertyNames<GetStoresQuery>());
        Assert.Contains(nameof(GetCustomerCategoriesQuery.SearchTerm), PropertyNames<GetCustomerCategoriesQuery>());
        Assert.Contains(nameof(GetStoreCategoriesQuery.SearchTerm), PropertyNames<GetStoreCategoriesQuery>());

        string stores = Source("Stores", "Queries", "GetStores", "GetStoresQueryHandler.cs");
        Assert.Contains("PagingNormalizer.Normalize(request.Page, request.PageSize, request.SearchTerm)", stores, StringComparison.Ordinal);
        Assert.Contains("term, page, pageSize", stores, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR s.CustomerId = @CustomerId", stores, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", stores, StringComparison.Ordinal);
        Assert.Contains("OFFSET @Offset ROWS", stores, StringComparison.Ordinal);

        string customerCategories = Source("CustomerCategories", "Queries", "List", "GetCustomerCategoriesQueryHandler.cs");
        Assert.Contains("term, page, pageSize", customerCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(cc.Name) LIKE '%' + LOWER(@Search) + '%'", customerCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(cc.Slug) LIKE '%' + LOWER(@Search) + '%'", customerCategories, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", customerCategories, StringComparison.Ordinal);

        string storeCategories = Source("StoreCategories", "Queries", "List", "GetStoreCategoriesQueryHandler.cs");
        Assert.Contains("term, page, pageSize", storeCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(sc.Name) LIKE '%' + LOWER(@Search) + '%'", storeCategories, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(32), sc.DiscountPercent)", storeCategories, StringComparison.Ordinal);
        Assert.Contains("SELECT COUNT(*) {baseSql}", storeCategories, StringComparison.Ordinal);
    }

    [Fact]
    public void Lookup_and_intelligence_lists_search_response_fields_with_existing_filters()
    {
        string customerCategories = Source("CustomerCategories", "Queries", "GetAll", "GetAllCustomerCategoriesQueryHandler.cs");
        string storeCategories = Source("StoreCategories", "Queries", "GetAll", "GetAllStoreCategoriesQueryHandler.cs");
        string storeBranches = Source("Stores", "Queries", "GetStoreVendorBranches", "GetStoreVendorBranchesQueryHandler.cs");
        string customers = Source("Customers", "Queries", "GetIntelligenceCustomers", "GetIntelligenceCustomersQueryHandler.cs");
        string stores = Source("Stores", "Queries", "GetIntelligenceStores", "GetIntelligenceStoresQueryHandler.cs");
        Assert.Contains(nameof(GetAllCustomerCategoriesQuery.SearchTerm), PropertyNames<GetAllCustomerCategoriesQuery>());
        Assert.Contains(nameof(GetStoreVendorBranchesQuery.SearchTerm), PropertyNames<GetStoreVendorBranchesQuery>());
        Assert.Contains(nameof(GetIntelligenceCustomersQuery.SearchTerm), PropertyNames<GetIntelligenceCustomersQuery>());
        Assert.Contains(nameof(GetIntelligenceStoresQuery.SearchTerm), PropertyNames<GetIntelligenceStoresQuery>());
        Assert.Contains("@OnlyActive = 0 OR cc.IsActive = 1", customerCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(cc.Name) LIKE N'%' + LOWER(@Search) + N'%'", customerCategories, StringComparison.Ordinal);
        Assert.Contains("CONVERT(nvarchar(36), sc.[Id]) LIKE N'%' + @Search + N'%'", storeCategories, StringComparison.Ordinal);
        Assert.Contains("FETCH NEXT @Take ROWS ONLY", storeCategories, StringComparison.Ordinal);
        Assert.Contains("item.VendorBranchCode.Contains(term", storeBranches, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.Code) LIKE N'%' + LOWER(@Search) + N'%'", customers, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (1000)", customers, StringComparison.Ordinal);
        Assert.Contains("@CustomerId IS NULL OR s.CustomerId = @CustomerId", stores, StringComparison.Ordinal);
        Assert.Contains("SELECT TOP (2000)", stores, StringComparison.Ordinal);
    }

    [Fact]
    public void Portal_lists_search_displayed_fields_and_keep_access_filters()
    {
        Assert.Contains(nameof(GetAccessibleCustomersQuery.SearchTerm), PropertyNames<GetAccessibleCustomersQuery>());
        Assert.Contains(nameof(GetAccessibleStoresQuery.SearchTerm), PropertyNames<GetAccessibleStoresQuery>());
        Assert.Contains(nameof(GetMyStoresQuery.SearchTerm), PropertyNames<GetMyStoresQuery>());
        Assert.Contains(nameof(GetStoreAccessGrantsQuery.SearchTerm), PropertyNames<GetStoreAccessGrantsQuery>());
        Assert.Contains(nameof(AssignedCustomerCategoriesQuery.SearchTerm), PropertyNames<AssignedCustomerCategoriesQuery>());
        Assert.Contains(nameof(AssignedStoreCategoriesQuery.SearchTerm), PropertyNames<AssignedStoreCategoriesQuery>());

        string customers = Source("Customers", "Queries", "GetAccessibleCustomers", "GetAccessibleCustomersQueryHandler.cs");
        string stores = Source("Customers", "Queries", "GetAccessibleStores", "GetAccessibleStoresQueryHandler.cs");
        string myStores = Source("Customers", "Queries", "GetMyStores", "GetMyStoresQueryHandler.cs");
        string grants = Source("Customers", "Queries", "GetStoreAccessGrants", "GetStoreAccessGrantsQueryHandler.cs");
        string customerCategories = Source("Customers", "Queries", "GetCustomerCategories", "GetCustomerCategoriesQueryHandler.cs");
        string storeCategories = Source("Stores", "Queries", "GetStoreCategories", "GetStoreCategoriesQueryHandler.cs");

        Assert.Contains("m.[UserId] = @UserId", customers, StringComparison.Ordinal);
        Assert.Contains("LOWER(c.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", customers, StringComparison.Ordinal);
        Assert.Contains("@Search IS NULL", customers, StringComparison.Ordinal);
        Assert.Contains("s.CustomerId = @CustomerId", stores, StringComparison.Ordinal);
        Assert.Contains("scope.Value, cancellationToken", stores, StringComparison.Ordinal);
        Assert.Contains("store.Name.Contains(term", stores, StringComparison.Ordinal);
        Assert.Contains("store.Name.Contains(term", myStores, StringComparison.Ordinal);
        Assert.Contains("store.Address.Contains(term", myStores, StringComparison.Ordinal);
        Assert.Contains("branch.VendorName.Contains(term", myStores, StringComparison.Ordinal);
        Assert.Contains("item.CustomerName.Contains(term", grants, StringComparison.Ordinal);
        Assert.Contains("item.StoreName.Contains(term", grants, StringComparison.Ordinal);
        Assert.Contains("WHERE UserId = @UserId", grants, StringComparison.Ordinal);
        Assert.Contains("m.CustomerId = @CustomerId", customerCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(cc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", customerCategories, StringComparison.Ordinal);
        Assert.Contains("m.StoreId = @StoreId", storeCategories, StringComparison.Ordinal);
        Assert.Contains("LOWER(sc.[Name]) LIKE N'%' + LOWER(@Search) + N'%'", storeCategories, StringComparison.Ordinal);
    }

    private static IEnumerable<string> PropertyNames<T>() =>
        typeof(T).GetProperties().Select(property => property.Name);

    private static string Source(params string[] relativeParts)
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null)
        {
            string candidate = Path.Combine(
                [dir.FullName, "src", "Modules", "Customers", "src", "OrderPro.Modules.Customers.Application", .. relativeParts]);
            if (File.Exists(candidate))
            {
                string handler = File.ReadAllText(candidate);
                string infrastructure = Path.Combine(dir.FullName, "src", "Modules", "Customers", "src",
                    "OrderPro.Modules.Customers.Infrastructure");
                string[] repositoryNames = relativeParts[^1] switch
                {
                    "GetCitiesQueryHandler.cs" or "GetProvincesQueryHandler.cs" => ["GeographyQueryRepository.cs"],
                    "GetAdminStoreVendorBranchesQueryHandler.cs" => ["StoreVendorQueryRepository.cs"],
                    "GetAccessibleStoresQueryHandler.cs" or "GetStoreAccessGrantsQueryHandler.cs" => ["AccessQueryRepository.cs"],
                    "GetAllCustomerCategoriesQueryHandler.cs" or "GetAllStoreCategoriesQueryHandler.cs" => ["CategoryQueryRepository.cs"],
                    "GetCustomerCategoriesQueryHandler.cs" or "GetStoreCategoriesQueryHandler.cs" when relativeParts.Contains("List") => ["CategoryQueryRepository.cs"],
                    _ when relativeParts[0] == "Stores" || relativeParts[^1] == "GetCustomerStoresQueryHandler.cs" => ["StoreQueryRepository.cs"],
                    _ => ["CustomerQueryRepository.cs"]
                };
                string persistence = string.Join(Environment.NewLine, repositoryNames.Select(name =>
                    File.ReadAllText(Directory.EnumerateFiles(infrastructure, name, SearchOption.AllDirectories).Single())));
                if (relativeParts[^1] == "GetAccessibleStoresQueryHandler.cs")
                {
                    handler += File.ReadAllText(Path.Combine(dir.FullName, "src", "Modules", "Customers", "src",
                        "OrderPro.Modules.Customers.Application", "Customers", "Queries", "Access", "StoreOrderableAccess.cs"));
                }

                return handler + Environment.NewLine + persistence;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException($"{relativeParts[^1]} not found from test output directory.");
    }
}
