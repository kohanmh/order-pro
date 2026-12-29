using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.CustomerCategories.Queries.GetCustomerCategoriesByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomer;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCategories;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomersByIds;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetIntelligenceCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetServiceCapabilities;
using OrderPro.Modules.Customers.Application.Customers.Queries.ResolveCampaignUsers;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;
using OrderPro.Modules.Customers.Application.Geography.Cities.Queries.GetCities;
using OrderPro.Modules.Customers.Application.Geography.Countries.Queries.GetCountries;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Queries.GetProvinces;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.Get;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetAll;
using OrderPro.Modules.Customers.Application.StoreCategories.Queries.GetStoreCategoriesByIds;
using OrderPro.Modules.Customers.Domain.Customers;
using CustomerCategoryPageQuery = OrderPro.Modules.Customers.Application.CustomerCategories.Queries.List.GetCustomerCategoriesQuery;
using StoreCategoryPageQuery = OrderPro.Modules.Customers.Application.StoreCategories.Queries.List.GetStoreCategoriesQuery;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Customer_query_handlers_map_credit_scope_pages_and_lookup_rows() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var missing = Guid.NewGuid();
            CustomerResponse detail = (await SendCommandAsync(provider, new GetCustomerQuery(seed.Customer), ct)).Value;
            Assert.Equal((seed.Customer, 75m), (detail.Id, detail.RemainingCredit));
            Assert.Equal(8, Convert.FromBase64String(detail.RowVersion).Length);
            Assert.Equal(CustomerErrors.NotFound(missing), (await SendCommandAsync(provider, new GetCustomerQuery(missing), ct)).Error);
            Assert.Equal(seed.Customer, Assert.Single((await SendCommandAsync(provider, new GetAccessibleCustomersQuery(seed.Member), ct)).Value).Id);
            Assert.Equal(seed.OtherCustomer, Assert.Single((await SendCommandAsync(provider, new GetAccessibleCustomersQuery(seed.Outsider), ct)).Value).Id);

            var filters = new GetCustomersQuery(1, 1, IncludeDeleted: false, SortBy: "name", SortDirection: "asc");
            Assert.Equal(3, (await SendCommandAsync(provider, filters, ct)).Value.TotalCount);
            Assert.Equal(4, (await SendCommandAsync(provider, filters with { IncludeDeleted = true }, ct)).Value.TotalCount);
            Assert.Single((await SendCommandAsync(provider, filters with { CustomerCategoryId = seed.CustomerCategory }, ct)).Value.Items);
            Assert.Equal(seed.Customer, Assert.Single((await SendCommandAsync(provider,
                filters with { VendorId = seed.Vendor, VendorBranchId = seed.Branch }, ct)).Value.Items).Id);
            Assert.Empty((await SendCommandAsync(provider, filters with { SearchTerm = "missing'" }, ct)).Value.Items);
            Assert.Equal(CustomerErrors.InvalidSortField, (await SendCommandAsync(provider, filters with { SortBy = "unrecognized" }, ct)).Error);

            var admin = Guid.NewGuid();
            var search = new SearchCustomersQuery(null, false, 1, null, admin);
            SearchCustomersResponse page = (await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true), search, ct)).Value;
            Assert.True(page.HasNextPage);
            SearchCustomersResponse next = (await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true),
                search with { Cursor = page.NextCursor }, ct)).Value;
            Assert.False(next.HasNextPage);
            Assert.NotEqual(Assert.Single(page.Items).Id, Assert.Single(next.Items).Id);
            Assert.Equal(CustomerErrors.InvalidCursor, (await SendCommandAsync(provider, search with { Cursor = "invalid!" }, ct)).Error);
            Assert.Empty((await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true),
                search with { Search = "unknown'" }, ct)).Value.Items);

            Assert.Equal(seed.Customer, Assert.Single((await SendCommandAsync(provider,
                new GetCustomersByIdsQuery([seed.Customer, missing, seed.Customer, Guid.Empty]), ct)).Value).Id);
            Assert.Empty((await SendCommandAsync(provider, new GetCustomersByIdsQuery([]), ct)).Value);
            IntelligenceCustomerResponse insight = (await SendCommandAsync(provider, new GetIntelligenceCustomerQuery(seed.Customer), ct)).Value;
            Assert.Equal((seed.Customer, "OWN", 2), (insight.Id, insight.Code, insight.StoreCount));
            Assert.Contains((await SendCommandAsync(provider, new GetIntelligenceCustomersQuery(), ct)).Value, item => item == insight);
            Assert.Equal(CustomerErrors.NotFound(missing),
                (await SendCommandAsync(provider, new GetIntelligenceCustomerQuery(missing), ct)).Error);
            Assert.Equal(seed.CustomerCategory, Assert.Single((await SendCommandAsync(provider,
                new GetCustomerCategoriesQuery(seed.Customer), ct)).Value).Id);

            var ledger = new GetCustomerCreditLedgerQuery(seed.Customer, ChangeType: "Adjust");
            PaginatedResult<CustomerCreditLedgerResponse> entries = (await SendCommandAsync(provider, ledger, ct)).Value;
            Assert.Equal(1, entries.TotalCount);
            CustomerCreditLedgerResponse item = Assert.Single(entries.Items);
            Assert.Equal((seed.Customer, seed.Member, 25m), (item.CustomerId, item.CreatedByUserId, item.BalanceAfter));
            Assert.StartsWith("Fixture credit", item.Description, StringComparison.Ordinal);
            Assert.Null(item.OrderId);
            Assert.Null(item.OrderNumber);
            Assert.Empty((await SendCommandAsync(provider, ledger with { OrderNumber = "no order" }, ct)).Value.Items);
            Assert.Equal(CustomerErrors.NotFound(seed.ArchivedCustomer),
                (await SendCommandAsync(provider, ledger with { CustomerId = seed.ArchivedCustomer }, ct)).Error);
            Assert.Contains("credit-profile", (await SendCommandAsync(provider, new GetServiceCapabilitiesQuery(), ct)).Value.Capabilities);
        });

    [Fact]
    public Task Category_and_geography_queries_bind_filters_and_map_campaign_membership() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var missing = Guid.NewGuid();
            Assert.Equal("retail", (await SendCommandAsync(provider, new GetCustomerCategoryQuery(seed.CustomerCategory), ct)).Value.Slug);
            Assert.True((await SendCommandAsync(provider, new GetCustomerCategoryQuery(missing), ct)).IsFailure);
            Assert.Equal(seed.CustomerCategory,
                Assert.Single((await SendCommandAsync(provider, new GetAllCustomerCategoriesQuery(), ct)).Value).Id);
            Assert.Equal(2, (await SendCommandAsync(provider, new GetAllCustomerCategoriesQuery(false), ct)).Value.Count);
            Assert.Equal("Retail", Assert.Single((await SendCommandAsync(provider,
                new GetCustomerCategoriesByIdsQuery([missing, seed.CustomerCategory, seed.CustomerCategory]), ct)).Value).Name);
            Assert.Equal(1, (await SendCommandAsync(provider, new CustomerCategoryPageQuery(1, 10, "Retail"), ct)).Value.TotalCount);

            StoreCategoryDetailResponse details = (await SendCommandAsync(provider, new GetStoreCategoryQuery(seed.StoreCategory), ct)).Value;
            Assert.Equal(4m, details.DiscountPercent);
            Assert.Equal(seed.Delivery, Assert.Single(details.AllowedDeliveryMethodIds));
            Assert.Empty(details.AllowedPaymentMethodIds);
            Assert.True((await SendCommandAsync(provider, new GetStoreCategoryQuery(missing), ct)).IsFailure);
            Assert.Equal("Default category", Assert.Single((await SendCommandAsync(provider,
                new GetStoreCategoriesByIdsQuery([seed.StoreCategory, missing, seed.StoreCategory]), ct)).Value).Name);
            Assert.Equal(seed.OtherStoreCategory,
                Assert.Single((await SendCommandAsync(provider, new StoreCategoryPageQuery(1, 10, "Second"), ct)).Value.Items).Id);

            var search = new GetAllStoreCategoriesQuery(null, false, 1, null);
            StoreCategorySearchResponse first = (await SendCommandAsync(provider, search, ct)).Value;
            Assert.True(first.HasNextPage);
            StoreCategorySearchResponse second = (await SendCommandAsync(provider, search with { Cursor = first.NextCursor }, ct)).Value;
            Assert.False(second.HasNextPage);
            Assert.NotEqual(Assert.Single(first.Items).Id, Assert.Single(second.Items).Id);
            Assert.True((await SendCommandAsync(provider, search with { Cursor = "invalid!" }, ct)).IsFailure);

            CampaignCategoryValidationResponse validation = (await SendCommandAsync(provider,
                new ValidateCampaignCategoriesQuery([seed.CustomerCategory, seed.InactiveCategory], [seed.StoreCategory, missing]), ct)).Value;
            Assert.False(validation.IsValid);
            Assert.Equal(seed.InactiveCategory, Assert.Single(validation.InvalidCustomerCategoryIds));
            Assert.Equal(missing, Assert.Single(validation.InvalidStoreCategoryIds));
            Guid[] campaignUsers = [.. (await SendCommandAsync(provider,
                new ResolveCampaignUsersQuery([seed.CustomerCategory], [seed.StoreCategory]), ct)).Value];
            Assert.Equal(new[] { seed.Member, seed.Restricted }.Order(), campaignUsers.Order());
            Assert.DoesNotContain(seed.Outsider, campaignUsers);

            Assert.Equal(seed.Country, Assert.Single((await SendCommandAsync(provider, new GetCountriesQuery(1, 10, "IRN"), ct)).Value.Items).Id);
            Assert.Equal(seed.Province, Assert.Single((await SendCommandAsync(provider,
                new GetProvincesQuery(1, 10, seed.Country, "Tehran"), ct)).Value.Items).Id);
            Assert.Equal(seed.City, Assert.Single((await SendCommandAsync(provider,
                new GetCitiesQuery(1, 10, seed.Country, seed.Province, "City"), ct)).Value.Items).Id);
            Assert.Empty((await SendCommandAsync(provider, new GetCitiesQuery(1, 10, int.MaxValue, seed.Province), ct)).Value.Items);
        });
}
