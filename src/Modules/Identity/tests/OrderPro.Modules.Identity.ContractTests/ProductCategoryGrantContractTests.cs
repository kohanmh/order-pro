using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.ContractTests;

public sealed class ProductCategoryGrantContractTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task Maps_the_existing_application_lookup(bool hasAssignments, bool invalidAssignment)
    {
        var user = Guid.NewGuid();
        Guid category = invalidAssignment ? Guid.Empty : Guid.NewGuid();
        Guid[] assignments = hasAssignments ? [category] : [];
        CancellationToken token = TestContext.Current.CancellationToken;
        using ServiceProvider services = CreateServices((query, cancellationToken) =>
        {
            Assert.Equal(user, query.UserId);
            Assert.Equal(token, cancellationToken);
            return Result.Success<IReadOnlyList<Guid>>(assignments);
        });

        Result<IdentityProductCategoryGrant> grant =
            await CreateApi(services).GetUserProductCategoryGrantAsync(user, token);

        Assert.True(grant.IsSuccess);
        Assert.Equal(hasAssignments, grant.Value.Restricted);
        Assert.Equal(assignments.Where(id => id != Guid.Empty), grant.Value.CategoryIds);
    }

    [Fact]
    public async Task Empty_user_is_denied_before_the_application_lookup()
    {
        using ServiceProvider services = CreateServices((_, _) =>
            throw new InvalidOperationException("The application lookup must not run."));

        Result<IdentityProductCategoryGrant> result = await CreateApi(services)
            .GetUserProductCategoryGrantAsync(Guid.Empty, TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal("Identity.ProductCategoryUserRequired", result.Error.Code);
    }

    [Fact]
    public async Task Application_failure_is_returned_with_the_original_error()
    {
        var error = Error.NotFound("Identity.UserMissing", "The requested user was not found.");
        using ServiceProvider services = CreateServices((_, _) => Result.Failure<IReadOnlyList<Guid>>(error));

        Result<IdentityProductCategoryGrant> result = await CreateApi(services)
            .GetUserProductCategoryGrantAsync(Guid.NewGuid(), TestContext.Current.CancellationToken);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    [Fact]
    public async Task Infrastructure_failure_is_not_converted_into_a_grant()
    {
        var expected = new InvalidOperationException("Identity data is unavailable.");
        using ServiceProvider services = CreateServices((_, _) => throw expected);

        Assert.Same(expected, await Assert.ThrowsAsync<InvalidOperationException>(() => CreateApi(services)
            .GetUserProductCategoryGrantAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task Cancellation_prevents_dispatch()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        using ServiceProvider services = CreateServices((_, _) =>
            throw new InvalidOperationException("The application lookup must not run."));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateApi(services).GetUserProductCategoryGrantAsync(Guid.NewGuid(), cancellation.Token));
    }

    private static IdentityCategoryGrantApi CreateApi(IServiceProvider services) =>
        new(new Mediator(services), NullLogger<IdentityCategoryGrantApi>.Instance);

    private static ServiceProvider CreateServices(
        Func<GetUserProductCategoriesQuery, CancellationToken, Result<IReadOnlyList<Guid>>> lookup) =>
        new ServiceCollection()
            .AddSingleton<IRequestHandler<GetUserProductCategoriesQuery, Result<IReadOnlyList<Guid>>>>(new QueryHandler(lookup))
            .BuildServiceProvider();

    private sealed class QueryHandler(
        Func<GetUserProductCategoriesQuery, CancellationToken, Result<IReadOnlyList<Guid>>> lookup)
        : IRequestHandler<GetUserProductCategoriesQuery, Result<IReadOnlyList<Guid>>>
    {
        public Task<Result<IReadOnlyList<Guid>>> Handle(GetUserProductCategoriesQuery request, CancellationToken cancellationToken) =>
            Task.FromResult(lookup(request, cancellationToken));
    }

    private sealed class UnusedPostalInquiry : IPostalCodeInquiry
    {
        public Task<Result<PostalCodeInquiryResult>> InquireAsync(string postalCode, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
