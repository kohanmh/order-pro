using OrderPro.Modules.Customers.Infrastructure.Database.Commands;
using System.Data.Common;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Application.Authentication;
using OrderPro.BuildingBlocks.Application.Caching;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetAccessibleStores;
using OrderPro.Modules.Customers.Domain.Customers;
using OrderPro.Modules.Customers.Domain.Customers.CustomerMemberships;
using OrderPro.Modules.Customers.Domain.Stores;
using OrderPro.Modules.Customers.Domain.Stores.StoreAccessGrants;
using OrderPro.Modules.Customers.Infrastructure.Database;
using OrderPro.Modules.Customers.PublicApi;

namespace OrderPro.Modules.Customers.IntegrationTests;

public sealed partial class CustomersCommandPersistenceSqlTests
{
    [Fact]
    public Task Public_api_authorizes_on_primary_with_membership_grants_ownership_and_current_status() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
            var member = Guid.NewGuid();
            var restricted = Guid.NewGuid();
            var grantOnly = Guid.NewGuid();
            var otherUser = Guid.NewGuid();

            Customer customer = NewCustomer(Guid.NewGuid());
            Customer other = NewCustomer(Guid.NewGuid());
            Customer inactive = NewCustomer(Guid.NewGuid());
            Customer deleted = NewCustomer(Guid.NewGuid());
            DateTime now = DateTime.UtcNow;
            inactive.SetActive(false, now);
            deleted.Delete(null, null, now);

            Store allowed = Store.Create(customer.Id, "Allowed", "ALLOWED", now).Value;
            Store unassigned = Store.Create(customer.Id, "Unassigned", "UNASSIGNED", now).Value;
            Store closed = Store.Create(customer.Id, "Closed", "CLOSED", now, isActive: false).Value;
            Store foreign = Store.Create(other.Id, "Foreign", "FOREIGN", now).Value;
            Store inactiveCustomerStore = Store.Create(inactive.Id, "Inactive customer", "INACTIVE", now).Value;
            Store deletedCustomerStore = Store.Create(deleted.Id, "Deleted customer", "DELETED", now).Value;

            db.AddRange(customer, other, inactive, deleted, allowed, unassigned, closed, foreign,
                inactiveCustomerStore, deletedCustomerStore,
                CustomerMembership.Create(member, customer.Id),
                CustomerMembership.Create(restricted, customer.Id),
                CustomerMembership.Create(member, inactive.Id),
                CustomerMembership.Create(member, deleted.Id),
                StoreAccessGrant.Create(restricted, customer.Id, allowed.Id),
                StoreAccessGrant.Create(grantOnly, customer.Id, allowed.Id));
            await new CustomersUnitOfWork(db).SaveChangesAsync(ct);

            ICustomerStoreAccessApi access = services.GetRequiredService<ICustomerStoreAccessApi>();
            ICustomerApi legacy = services.GetRequiredService<ICustomerApi>();
            ISender sender = services.GetRequiredService<ISender>();
            Assert.IsType<FailingReadConnectionFactory>(services.GetRequiredService<IDbConnectionFactory>());
            Assert.True((await access.CheckStoreAccessAsync(member, customer.Id, unassigned.Id, ct)).Value);
            Assert.True((await access.CheckStoreAccessAsync(restricted, customer.Id, allowed.Id, ct)).Value);
            Assert.True(await legacy.IsStoreAccessibleAsync(member, customer.Id, allowed.Id, ct));

            foreach ((Guid user, Guid owner, Guid store) in new[]
            {
                (restricted, customer.Id, unassigned.Id),
                (grantOnly, customer.Id, allowed.Id),
                (otherUser, customer.Id, allowed.Id),
                (member, customer.Id, foreign.Id),
                (member, customer.Id, closed.Id),
                (member, inactive.Id, inactiveCustomerStore.Id),
                (Guid.Empty, customer.Id, allowed.Id)
            })
            {
                Assert.Equal("Customers.StoreAccessDenied", (await access.CheckStoreAccessAsync(user, owner, store, ct)).Error.Code);
                Assert.False(await legacy.IsStoreAccessibleAsync(user, owner, store, ct));
            }

            Assert.False((await access.ValidateActiveResourceScopeAsync(customer.Id, foreign.Id, ct)).Value);
            Assert.True((await access.ValidateActiveResourceScopeAsync(customer.Id, allowed.Id, ct)).Value);
            Assert.True((await access.ValidateActiveResourceScopeAsync(customer.Id, null, ct)).Value);
            Assert.False((await access.ValidateActiveResourceScopeAsync(inactive.Id, null, ct)).Value);
            Assert.Equal(ErrorType.NotFound, (await access.CheckStoreAccessAsync(member, customer.Id, Guid.NewGuid(), ct)).Error.Type);
            Assert.Equal(ErrorType.NotFound, (await access.CheckStoreAccessAsync(member, deleted.Id, deletedCustomerStore.Id, ct)).Error.Type);
            Assert.Equal("Customers.StoreAccessDenied", (await sender.Send(new GetAccessibleStoresQuery(otherUser, customer.Id), ct)).Error.Code);
            Assert.Equal(allowed.Id, Assert.Single((await sender.Send(new GetAccessibleStoresQuery(restricted, customer.Id), ct)).Value).Id);
            Assert.True((await legacy.EnsurePricingScopeAsync(null, null, Guid.Empty, ct)).IsSuccess);
            Assert.Equal("Customers.InvalidPricingScope", (await legacy.EnsurePricingScopeAsync(customer.Id, allowed.Id, Guid.Empty, ct)).Error.Code);
        });

    [Fact]
    public Task Storefront_validates_delegation_against_the_current_session_and_limits_store_scope()
    {
        const string handle = "test-session";
        var cache = new VisitorSessionCache();
        return WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            CustomersDbContext db = services.GetRequiredService<CustomersDbContext>();
            Customer customer = NewCustomer(Guid.NewGuid());
            Store allowed = Store.Create(customer.Id, "Allowed", "ALLOWED", DateTime.UtcNow).Value;
            Store outsideVisit = Store.Create(customer.Id, "Outside visit", "OUTSIDE", DateTime.UtcNow).Value;
            var subject = Guid.NewGuid();
            var member = Guid.NewGuid();
            db.AddRange(customer, allowed, outsideVisit, CustomerMembership.Create(member, customer.Id));
            await new CustomersUnitOfWork(db).SaveChangesAsync(ct);

            var proof = new VisitorStoreSession(subject, Guid.NewGuid(), Guid.NewGuid(), customer.Id, allowed.Id);
            ICustomerStoreAccessApi api = services.GetRequiredService<ICustomerStoreAccessApi>();
            ICustomerApi legacy = services.GetRequiredService<ICustomerApi>();
            ISender sender = services.GetRequiredService<ISender>();
            Assert.Equal("Customers.StoreAccessDenied", (await api.GetStorefrontAudienceForUserAsync(subject, customer.Id, allowed.Id, ct)).Error.Code);
            Assert.Equal("Customers.StoreAccessDenied", (await sender.Send(new GetAccessibleStoresQuery(subject, customer.Id, allowed.Id), ct)).Error.Code);
            Assert.True((await api.GetStorefrontAudienceForUserAsync(member, customer.Id, allowed.Id, ct)).IsSuccess);
            Assert.True((await api.GetDiscountCategoriesAsync(member, customer.Id, allowed.Id, ct)).IsSuccess);

            cache.Session = proof;
            IHttpContextAccessor accessor = services.GetRequiredService<IHttpContextAccessor>();
            var http = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                [
                    new Claim("sub", subject.ToString()),
                    new Claim(VisitorStoreSessionContract.ActorClaim, proof.ActorId.ToString()),
                    new Claim(VisitorStoreSessionContract.VisitClaim, proof.VisitId.ToString()),
                    new Claim(VisitorStoreSessionContract.CustomerClaim, customer.Id.ToString()),
                    new Claim(VisitorStoreSessionContract.StoreClaim, allowed.Id.ToString())
                ], "Test"))
            };
            http.Request.Headers[VisitorStoreSessionContract.HeaderName] = handle;
            accessor.HttpContext = http;

            try
            {
                Assert.True(await legacy.IsStoreAccessibleAsync(subject, customer.Id, allowed.Id, ct));
                Assert.Equal(allowed.Id, (await api.GetStorefrontAudienceForUserAsync(subject, customer.Id, allowed.Id, ct)).Value.StoreId);
                Assert.False(await legacy.IsStoreAccessibleAsync(subject, customer.Id, outsideVisit.Id, ct));
                Assert.False(await legacy.IsStoreAccessibleAsync(member, customer.Id, allowed.Id, ct));
                Assert.Equal(allowed.Id, Assert.Single((await sender.Send(new GetAccessibleStoresQuery(subject, customer.Id), ct)).Value).Id);

                cache.Session = proof with { VisitId = Guid.NewGuid() };
                Assert.False(await legacy.IsStoreAccessibleAsync(subject, customer.Id, allowed.Id, ct));
                cache.Session = null;
                Assert.Equal("Customers.StoreAccessDenied", (await api.GetStorefrontAudienceForUserAsync(subject, customer.Id, allowed.Id, ct)).Error.Code);
            }
            finally
            {
                accessor.HttpContext = null;
            }
        }, services => services.AddSingleton<ICacheService>(cache), useReadDatabase: true);
    }

    [Fact]
    public Task Sql_failures_reach_typed_and_legacy_lookup_callers_and_di_aliases_share_the_scoped_facade() =>
        WithDatabaseAsync(async (provider, ct) =>
        {
            await using AsyncServiceScope scope = provider.CreateAsyncScope();
            IServiceProvider services = scope.ServiceProvider;
            ICustomerApi legacy = services.GetRequiredService<ICustomerApi>();
            ICustomerDirectoryApi directory = services.GetRequiredService<ICustomerDirectoryApi>();
            Assert.Same(legacy, directory);
            Assert.Same(legacy, services.GetRequiredService<ICustomerStoreAccessApi>());
            Assert.Same(legacy, services.GetRequiredService<ICustomersImportApi>());
            Assert.Same(legacy, services.GetRequiredService<ICustomerCheckoutApi>());
            await using AsyncServiceScope separate = provider.CreateAsyncScope();
            Assert.NotSame(legacy, separate.ServiceProvider.GetRequiredService<ICustomerApi>());

            Assert.Empty((await directory.LookupCustomerNamesAsync([], ct)).Value);
            Assert.Empty(await legacy.GetCustomerNamesAsync([], ct));
            Guid[] ids = [Guid.NewGuid()];
            SqlException newFailure = await Assert.ThrowsAsync<SqlException>(() => directory.LookupCustomerNamesAsync(ids, ct));
            SqlException legacyFailure = await Assert.ThrowsAsync<SqlException>(() => legacy.GetCustomerNamesAsync(ids, ct));
            Assert.Equal(208, newFailure.Number);
            Assert.Equal(208, legacyFailure.Number);
        }, services => services.AddSingleton<IDbConnectionFactory, EmptySqlReadDatabase>());

    private sealed class VisitorSessionCache : ICacheService
    {
        public VisitorStoreSession? Session { get; set; }

        public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
        {
            Assert.Equal(VisitorStoreSessionContract.CacheKey("test-session"), key);
            return Task.FromResult(Session is T session ? session : default);
        }

        public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class EmptySqlReadDatabase : IDbConnectionFactory
    {
        public async ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            var settings = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("ORDERPRO_READ_TEST_SQL"))
            {
                InitialCatalog = "tempdb"
            };
            var connection = new SqlConnection(settings.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            return connection;
        }
    }
}
