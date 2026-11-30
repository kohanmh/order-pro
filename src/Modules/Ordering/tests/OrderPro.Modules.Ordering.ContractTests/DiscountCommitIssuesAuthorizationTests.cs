using Asp.Versioning;
using Asp.Versioning.Builder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Ordering.Presentation;
using OrderPro.Modules.Ordering.Presentation.Orders;

namespace OrderPro.Modules.Ordering.ContractTests;

public sealed class DiscountCommitIssuesAuthorizationTests
{
    [Fact]
    public void Recovery_routes_require_ordering_admin_permission()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioningConfiguration();
        builder.Services.AddSingleton<ISender>(_ => null!);
        WebApplication app = builder.Build();
        ApiVersionSet versionSet = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        RouteGroupBuilder group = app.MapGroup(string.Empty).WithApiVersionSet(versionSet);
        new GetDiscountCommitIssues().MapEndpoint(group);
        new RetryDiscountCommitIssue().MapEndpoint(group);

        RouteEndpoint[] routes = [.. ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.RoutePattern.RawText?.Contains(
                "ordering/admin/discount-commit-issues", StringComparison.Ordinal) == true)];
        Assert.Equal(2, routes.Length);
        Assert.All(routes, route => Assert.Equal(
            Permissions.ManageOrdering,
            route.Metadata.GetMetadata<AuthorizeAttribute>()?.Policy));
    }
}
