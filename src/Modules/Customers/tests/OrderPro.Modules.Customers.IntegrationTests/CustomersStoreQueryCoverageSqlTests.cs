using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.FindNearbyActiveStoreIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetIntelligenceStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStore;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreCategories;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStores;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByCustomerIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoresByIds;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Stores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Store_query_handlers_preserve_owner_filters_sort_ties_and_nullable_geography() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var missing = Guid.NewGuid();
            Assert.Equal(3, (await SendCommandAsync(provider, new GetStoreOptionsQuery(), ct)).Value.Count);
            Assert.Equal(seed.Store, Assert.Single((await SendCommandAsync(provider,
                new GetStoresByIdsQuery([seed.Store, missing, seed.Store]), ct)).Value).Id);
            Assert.Empty((await SendCommandAsync(provider, new GetStoresByIdsQuery([missing]), ct)).Value);

            IReadOnlyList<CustomerStoresResponse> groups = (await SendCommandAsync(provider,
                new GetStoresByCustomerIdsQuery([seed.Customer, seed.OtherCustomer, seed.Customer]), ct)).Value;
            Assert.Equal(2, groups.Count);
            Assert.Equal(seed.ForeignStore, Assert.Single(Assert.Single(groups, item => item.CustomerId == seed.OtherCustomer).Stores).Id);
            Assert.Equal(3, Assert.Single(groups, item => item.CustomerId == seed.Customer).Stores.Count);
            IReadOnlyList<CustomerStoreResponse> customerStores = (await SendCommandAsync(provider, new GetCustomerStoresQuery(seed.Customer), ct)).Value;
            Assert.Equal(3, customerStores.Count);
            Assert.All(customerStores, item => Assert.Equal(seed.Customer, item.CustomerId));
            Assert.False(Assert.Single(customerStores, item => item.Id == seed.ClosedStore).IsActive);
            Assert.Equal(CustomerErrors.NotFound(missing),
                (await SendCommandAsync(provider, new GetCustomerStoresQuery(missing), ct)).Error);

            IntelligenceStoreResponse insight = (await SendCommandAsync(provider, new GetIntelligenceStoreQuery(seed.Store), ct)).Value;
            Assert.Equal((seed.Store, seed.Customer, seed.City), (insight.Id, insight.CustomerId, insight.CityId));
            Assert.Contains((await SendCommandAsync(provider, new GetIntelligenceStoresQuery(seed.Customer), ct)).Value, item => item == insight);
            Assert.True((await SendCommandAsync(provider, new GetIntelligenceStoreQuery(missing), ct)).IsFailure);

            StoreResponse store = (await SendCommandAsync(provider, new GetStoreQuery(seed.Store), ct)).Value;
            Assert.NotNull(store.City);
            Assert.Null((await SendCommandAsync(provider, new GetStoreQuery(seed.SecondStore), ct)).Value.City);
            Assert.Equal(seed.StoreCategory,
                Assert.Single((await SendCommandAsync(provider, new GetStoreCategoriesQuery(seed.Store), ct)).Value).Id);

            var offset = new GetStoresQuery(1, 1, seed.Customer, "Market");
            PaginatedResult<StoreItemResponse> first = (await SendCommandAsync(provider, offset, ct)).Value;
            PaginatedResult<StoreItemResponse> next = (await SendCommandAsync(provider, offset with { Page = 2 }, ct)).Value;
            Assert.Equal(2, first.TotalCount);
            Assert.Equal(2, next.TotalCount);
            Assert.Equal(new[] { seed.Store, seed.SecondStore }.Order(),
                new[] { Assert.Single(first.Items).Id, Assert.Single(next.Items).Id }.Order());
            Assert.Equal(Assert.Single(first.Items).Id,
                Assert.Single((await SendCommandAsync(provider, offset, ct)).Value.Items).Id);
            Assert.Empty((await SendCommandAsync(provider, offset with { Page = int.MaxValue }, ct)).Value.Items);
            Assert.Empty((await SendCommandAsync(provider, offset with { CustomerId = seed.ArchivedCustomer, SearchTerm = "" }, ct)).Value.Items);

            var cursor = new SearchStoresQuery("Market", false, 1, null, seed.Member, seed.Customer);
            SearchStoresResponse page = (await SendCommandAsync(provider, cursor, ct)).Value;
            Assert.True(page.HasNextPage);
            SearchStoresResponse final = (await SendCommandAsync(provider, cursor with { Cursor = page.NextCursor }, ct)).Value;
            Assert.False(final.HasNextPage);
            Assert.Equal(new[] { seed.Store, seed.SecondStore }.Order(),
                new[] { Assert.Single(page.Items).Id, Assert.Single(final.Items).Id }.Order());
            Assert.Equal(StoreErrors.InvalidCursor, (await SendCommandAsync(provider, cursor with { Cursor = "invalid!" }, ct)).Error);
            Assert.Empty((await SendCommandAsync(provider, cursor with { Search = "unmatched '" }, ct)).Value.Items);

            Assert.Equal(seed.SecondStore, Assert.Single((await SendCommandAsync(provider,
                new FindNearbyActiveStoreIdsQuery(seed.Store, 2, 10), ct)).Value));
            Assert.Empty((await SendCommandAsync(provider, new FindNearbyActiveStoreIdsQuery(seed.ClosedStore, 2, 10), ct)).Value);
            Assert.Empty((await SendCommandAsync(provider, new FindNearbyActiveStoreIdsQuery(seed.Store, 0, 10), ct)).Value);
        });
}
