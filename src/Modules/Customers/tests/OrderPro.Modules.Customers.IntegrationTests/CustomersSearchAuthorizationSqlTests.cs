using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.Customers.Application.Customers.Queries.Access;
using OrderPro.Modules.Customers.Application.Customers.Queries.SearchCustomers;
using OrderPro.Modules.Customers.Application.Stores.Queries.SearchStores;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Searches_scope_filters_and_page_boundaries_to_current_memberships_grants_and_admin_permission() =>
        WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var customers = new SearchCustomersQuery("Customer", false, 1, null, seed.Member);
            SearchCustomersResponse allowed = (await SendCommandAsync(provider, customers, ct)).Value;
            Assert.Equal(seed.Customer, Assert.Single(allowed.Items).Id);
            Assert.False(allowed.HasNextPage);
            Assert.Null(allowed.NextCursor);
            Assert.Empty((await SendCommandAsync(provider, customers with { Search = "OTHER", All = true }, ct)).Value.Items);
            Assert.Empty((await SendCommandAsync(provider, customers with { UserId = Guid.NewGuid(), All = true }, ct)).Value.Items);
            Assert.Equal(seed.OtherCustomer, Assert.Single((await SendCommandAsync(provider,
                customers with { UserId = seed.Outsider, All = true }, ct)).Value.Items).Id);

            var stores = new SearchStoresQuery(null, false, 1, null, seed.Restricted, null);
            SearchStoresResponse restricted = (await SendCommandAsync(provider, stores, ct)).Value;
            Assert.Equal(seed.Store, Assert.Single(restricted.Items).Id);
            Assert.False(restricted.HasNextPage);
            Assert.Null(restricted.NextCursor);
            Assert.Empty((await SendCommandAsync(provider, stores with { CustomerId = seed.OtherCustomer, All = true }, ct)).Value.Items);
            Assert.Empty((await SendCommandAsync(provider, stores with { Search = "Foreign", All = true }, ct)).Value.Items);
            SearchStoresResponse member = (await SendCommandAsync(provider, stores with { UserId = seed.Member, All = true }, ct)).Value;
            Assert.Equal(new[] { seed.Store, seed.SecondStore }.Order(), member.Items.Select(item => item.Id).Order());
            Assert.Equal(seed.ForeignStore, Assert.Single((await SendCommandAsync(provider,
                stores with { UserId = seed.Outsider, All = true }, ct)).Value.Items).Id);

            var admin = Guid.NewGuid();
            SearchCustomersResponse global = (await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true),
                customers with { UserId = admin }, ct)).Value;
            Assert.True(global.HasNextPage);
            SearchCustomersResponse globalNext = (await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true),
                customers with { UserId = admin, Cursor = global.NextCursor }, ct)).Value;
            Assert.False(globalNext.HasNextPage);
            Assert.Equal(new[] { seed.Customer, seed.OtherCustomer }.Order(),
                global.Items.Concat(globalNext.Items).Select(item => item.Id).Order());
            SearchStoresResponse globalStores = (await SendSearchAsAsync(provider, NewSearchContext(admin, canReadDirectory: true),
                stores with { UserId = admin, All = true }, ct)).Value;
            Assert.Equal(new[] { seed.Store, seed.SecondStore, seed.ForeignStore }.Order(),
                globalStores.Items.Select(item => item.Id).Order());
            Assert.Equal(seed.ForeignStore, Assert.Single((await SendSearchAsAsync(provider,
                NewSearchContext(admin, canReadDirectory: true),
                stores with { UserId = admin, CustomerId = seed.OtherCustomer }, ct)).Value.Items).Id);
            Assert.Empty((await SendSearchAsAsync(provider, NewSearchContext(admin), customers with { UserId = admin }, ct)).Value.Items);
            Assert.Equal(StoreOrderableAccess.Denied, (await SendSearchAsAsync(provider,
                NewSearchContext(seed.Member), stores with { UserId = seed.Outsider }, ct)).Error);
        });

    [Fact]
    public Task Delegated_search_requires_a_live_session_and_keeps_both_searches_inside_its_scope()
    {
        var cache = new SearchSessionCache();
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            var subject = Guid.NewGuid();
            var session = new VisitorStoreSession(subject, Guid.NewGuid(), Guid.NewGuid(), seed.Customer, seed.Store);
            cache.Session = session;
            var customers = new SearchCustomersQuery(null, false, 1, null, subject);
            var stores = new SearchStoresQuery(null, false, 1, null, subject, null);
            // Even a directory permission is bounded by the current delegated session.
            DefaultHttpContext http = NewSearchContext(subject, canReadDirectory: true, session);
            SearchCustomersResponse customer = (await SendSearchAsAsync(provider, http, customers, ct)).Value;
            Assert.Equal(seed.Customer, Assert.Single(customer.Items).Id);
            Assert.False(customer.HasNextPage);
            SearchStoresResponse store = (await SendSearchAsAsync(provider, http, stores, ct)).Value;
            Assert.Equal(seed.Store, Assert.Single(store.Items).Id);
            Assert.False(store.HasNextPage);
            Assert.Empty((await SendSearchAsAsync(provider, http, stores with { CustomerId = seed.OtherCustomer, All = true }, ct)).Value.Items);
            Assert.Empty((await SendSearchAsAsync(provider, http, customers with { Search = "OTHER", All = true }, ct)).Value.Items);

            cache.Session = session with { StoreId = seed.ForeignStore };
            DefaultHttpContext wrongOwner = NewSearchContext(subject, session: cache.Session);
            Assert.Empty((await SendSearchAsAsync(provider, wrongOwner, customers, ct)).Value.Items);
            Assert.Empty((await SendSearchAsAsync(provider, wrongOwner, stores, ct)).Value.Items);

            cache.Session = session with { SubjectId = seed.Restricted, StoreId = seed.SecondStore };
            DefaultHttpContext missingGrant = NewSearchContext(seed.Restricted, session: cache.Session);
            Assert.Empty((await SendSearchAsAsync(provider, missingGrant, customers with { UserId = seed.Restricted }, ct)).Value.Items);
            Assert.Empty((await SendSearchAsAsync(provider, missingGrant, stores with { UserId = seed.Restricted }, ct)).Value.Items);

            cache.Session = null;
            Assert.Equal(StoreOrderableAccess.Denied, (await SendSearchAsAsync(provider, http, customers, ct)).Error);
            Assert.Equal(StoreOrderableAccess.Denied, (await SendSearchAsAsync(provider, http, stores, ct)).Error);
        }, services => services.AddSingleton<ICacheService>(cache));
    }

    [Fact]
    public Task Caller_PublicApi_applies_identity_permissions_and_store_ownership()
    {
        var cache = new SearchSessionCache();
        return WithQueryCoverageAsync(async (provider, seed, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            ICustomerDirectoryApi directory = scope.ServiceProvider.GetRequiredService<ICustomerDirectoryApi>();
            ICustomerStoreAccessApi access = scope.ServiceProvider.GetRequiredService<ICustomerStoreAccessApi>();
            IHttpContextAccessor accessor = provider.GetRequiredService<IHttpContextAccessor>();
            var context = new DefaultHttpContext();
            accessor.HttpContext = context;
            try
            {
                Assert.True((await directory.ValidateCampaignCategoriesAsync([], [], ct)).IsFailure);
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(CustomClaims.Sub, "invalid")], "fixture"));
                Assert.True((await directory.ValidateCampaignCategoriesAsync([], [], ct)).IsFailure);
                Assert.False(await access.CanCurrentUserAccessStoreAsync(seed.Customer, seed.Store, ct));

                context.User = NewSearchContext(seed.Restricted).User;
                var identity = (ClaimsIdentity)context.User.Identity!;
                identity.AddClaim(new Claim(CustomClaims.Permission, CustomerDirectoryPermissions.ProfileRead));
                Assert.True(await access.CanCurrentUserAccessStoreAsync(seed.Customer, seed.Store, ct));
                Assert.False(await access.CanCurrentUserAccessStoreAsync(seed.Customer, seed.SecondStore, ct));
                Assert.False(await access.CanCurrentUserAccessStoreAsync(seed.Customer, seed.ForeignStore, ct));
                Assert.False(await access.CanCurrentUserAccessStoreAsync(seed.OtherCustomer, seed.Store, ct));
                Assert.Empty((await directory.ListDirectoryCustomersAsync(1, 10, "", ct)).Items);
                Assert.False((await directory.ValidateCampaignCategoriesAsync([Guid.NewGuid()], [], ct)).Value);
                Assert.Empty(await directory.GetAuthorizedStoreCategoryNamesAsync([seed.StoreCategory], ct));
                identity.AddClaim(new Claim(CustomClaims.Permission, CustomerDirectoryPermissions.MasterData));
                Assert.Equal("Default category",
                    (await directory.GetAuthorizedStoreCategoryNamesAsync([seed.StoreCategory], ct))[seed.StoreCategory]);
                identity.AddClaim(new Claim(CustomClaims.Permission, CustomerDirectoryPermissions.Read));
                Assert.Contains((await directory.ListDirectoryCustomersAsync(1, 10, "", ct)).Items, item => item.Id == seed.Customer);

                var query = new SearchCustomersQuery("Customer", false, 1, null, seed.Member);
                Assert.Equal(StoreOrderableAccess.Denied, (await SendCommandAsync(provider, query, ct)).Error);
                var delegated = new VisitorStoreSession(seed.Restricted, Guid.NewGuid(), Guid.NewGuid(), seed.Customer, seed.Store);
                cache.Session = delegated with { SubjectId = seed.Member };
                accessor.HttpContext = NewSearchContext(seed.Restricted, session: delegated);
                Assert.Empty(await directory.GetScopedStoreNamesAsync([seed.Store], ct));
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }, services => services.AddSingleton<ICacheService>(cache));
    }

    private static DefaultHttpContext NewSearchContext(Guid user, bool canReadDirectory = false, VisitorStoreSession? session = null)
    {
        var identity = new ClaimsIdentity([new Claim(CustomClaims.Sub, user.ToString())], "Test");
        if (canReadDirectory)
        {
            identity.AddClaim(new Claim(CustomClaims.Permission, CustomerDirectoryPermissions.Read));
        }

        var http = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
        if (session is not null)
        {
            identity.AddClaims(
            [
                new Claim(VisitorStoreSessionContract.ActorClaim, session.ActorId.ToString()),
                new Claim(VisitorStoreSessionContract.VisitClaim, session.VisitId.ToString()),
                new Claim(VisitorStoreSessionContract.CustomerClaim, session.CustomerId.ToString()),
                new Claim(VisitorStoreSessionContract.StoreClaim, session.StoreId.ToString())
            ]);
            http.Request.Headers[VisitorStoreSessionContract.HeaderName] = SearchSessionCache.Handle;
        }

        return http;
    }

    private static async Task<Result<T>> SendSearchAsAsync<T>(
        ServiceProvider provider, HttpContext http, IRequest<Result<T>> request, CancellationToken ct)
    {
        IHttpContextAccessor accessor = provider.GetRequiredService<IHttpContextAccessor>();
        accessor.HttpContext = http;
        try
        {
            return await SendCommandAsync(provider, request, ct);
        }
        finally
        {
            accessor.HttpContext = null;
        }
    }

    private sealed class SearchSessionCache : ICacheService
    {
        public const string Handle = "search-test-session";
        public VisitorStoreSession? Session { get; set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            Assert.Equal(VisitorStoreSessionContract.CacheKey(Handle), key);
            return Task.FromResult(Session is T session ? session : default);
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
