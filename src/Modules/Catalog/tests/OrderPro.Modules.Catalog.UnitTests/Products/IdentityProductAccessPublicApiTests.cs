using OrderPro.Modules.Catalog.Bootstrapper;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Catalog.Application.Abstractions.Identity;
using OrderPro.Modules.Catalog.Application.Products.Queries.Shared;
using OrderPro.Modules.Catalog.Infrastructure;
using OrderPro.Modules.Catalog.Infrastructure.Identity;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Catalog.UnitTests.Products;

public sealed class IdentityProductAccessPublicApiTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Maps_valid_grants_without_http_configuration(bool restricted, bool hasRoots)
    {
        Guid[] roots = hasRoots ? [Guid.NewGuid()] : [];
        var identity = new IdentityStub((_, _) => Result.Success(new IdentityProductCategoryGrant(restricted, roots)));
        using ServiceProvider provider = CreateProvider(identity);
        using IServiceScope request = provider.CreateScope();
        IUserProductAccess access = request.ServiceProvider.GetRequiredService<IUserProductAccess>();

        Result<ProductCategoryGrant> grant = await access.GetAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.IsType<RequestCachedUserProductAccess>(access);
        Assert.True(grant.IsSuccess);
        Assert.Equal(restricted, grant.Value.Restricted);
        Assert.Equal(roots, grant.Value.Roots);
        Assert.Equal(1, identity.Calls);
    }

    [Fact]
    public async Task Cache_is_request_scoped_and_separates_user_ids()
    {
        var first = Guid.NewGuid();
        var second = Guid.NewGuid();
        var identity = new IdentityStub((id, _) =>
            Result.Success(new IdentityProductCategoryGrant(id != first, id == first ? [] : [id])));
        using ServiceProvider provider = CreateProvider(identity);
        using IServiceScope request = provider.CreateScope();
        using IServiceScope nextRequest = provider.CreateScope();
        IUserProductAccess access = request.ServiceProvider.GetRequiredService<IUserProductAccess>();
        IUserProductAccess next = nextRequest.ServiceProvider.GetRequiredService<IUserProductAccess>();
        CancellationToken token = TestContext.Current.CancellationToken;

        Assert.False((await access.GetAsync(first, token)).Value.Restricted);
        Assert.True((await access.GetAsync(second, token)).Value.Restricted);
        Assert.False((await access.GetAsync(first, token)).Value.Restricted);
        Assert.Equal(2, identity.Calls);
        Assert.False((await next.GetAsync(first, token)).Value.Restricted);
        Assert.Equal(3, identity.Calls);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Failure_is_preserved_is_not_cached_and_denies_categories(bool unauthorized)
    {
        Error error = unauthorized
            ? Error.Unauthorized("Identity.ActorRequired", "A user identity is required.")
            : Error.Problem("Identity.GrantUnavailable", "The grant could not be loaded.");
        var identity = new IdentityStub((_, _) => Result.Failure<IdentityProductCategoryGrant>(error));
        var access = new RequestCachedUserProductAccess(identity);
        var user = Guid.NewGuid();
        CancellationToken token = TestContext.Current.CancellationToken;

        Result<ProductCategoryGrant> grant = await access.GetAsync(user, token);
        Result<HashSet<Guid>?> scope = await UserCategoryScope.ExpandAsync(access, new ThrowingProductCards(), user, token);

        Assert.True(grant.IsFailure);
        Assert.Equal(error, grant.Error);
        Assert.Empty(Assert.IsType<HashSet<Guid>>(scope.Value));
        Assert.False(UserCategoryScope.Allows(scope.Value, [Guid.NewGuid()]));
        Assert.Equal(2, identity.Calls);
    }

    [Fact]
    public async Task Cancelled_request_cannot_reuse_a_cached_unrestricted_grant()
    {
        var identity = new IdentityStub((_, _) => Result.Success(new IdentityProductCategoryGrant(false, [])));
        var access = new RequestCachedUserProductAccess(identity);
        var user = Guid.NewGuid();
        await access.GetAsync(user, TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => access.GetAsync(user, cancellation.Token));
        Assert.Equal(1, identity.Calls);
    }

    [Fact]
    public async Task Infrastructure_failure_and_request_token_pass_through()
    {
        var expected = new InvalidOperationException("The read failed.");
        CancellationToken token = TestContext.Current.CancellationToken;
        var access = new RequestCachedUserProductAccess(new IdentityStub((_, actual) =>
        {
            Assert.Equal(token, actual);
            throw expected;
        }));

        Assert.Same(expected, await Assert.ThrowsAsync<InvalidOperationException>(() => access.GetAsync(Guid.NewGuid(), token)));
    }

    private static ServiceProvider CreateProvider(IIdentityCategoryGrantApi identity)
    {
        using var configuration = new ConfigurationManager { ["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=unused;User ID=fixture_read;Password=unused",
            ["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=unused;Integrated Security=true" };
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton(identity)
            .AddCatalogModule(configuration)
            .BuildServiceProvider();
    }

    private sealed class IdentityStub(Func<Guid, CancellationToken, Result<IdentityProductCategoryGrant>> lookup) : IIdentityCategoryGrantApi
    {
        public int Calls { get; private set; }

        public Task<Result<IdentityProductCategoryGrant>> GetUserProductCategoryGrantAsync(Guid userId, CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(lookup(userId, cancellationToken));
        }
    }
}
