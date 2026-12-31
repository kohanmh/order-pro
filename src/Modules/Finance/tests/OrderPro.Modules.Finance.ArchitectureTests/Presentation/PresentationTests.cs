using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using NetArchTest.Rules;
using OrderPro.BuildingBlocks.Application;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.Modules.Finance.ArchitectureTests.Abstractions;
using OrderPro.Modules.Finance.Bootstrapper;
using Asp.Versioning;
using Asp.Versioning.Builder;

namespace OrderPro.Modules.Finance.ArchitectureTests.Presentation;

public class PresentationTests : BaseTest
{
    [Fact]
    public async Task Bootstrapper_maps_all_53_versioned_routes_with_authorization()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Configuration["ConnectionStrings:WriteDatabase"] = "Server=unused;Database=fixture;User ID=writer;Password=unused";
        builder.Configuration["ConnectionStrings:ReadDatabase"] = "Server=unused;Database=fixture;User ID=reader;Password=unused";
        builder.Services.AddApplication([FinanceModule.ApplicationAssembly]);
        builder.Services.AddFinanceModule(builder.Configuration);
        await using WebApplication app = builder.Build();
        ApiVersionSet version = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).ReportApiVersions().Build();
        app.MapEndpoints(app.MapGroup("/v{version:apiVersion}").WithApiVersionSet(version));

        RouteEndpoint[] routes = [.. ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()];
        Assert.Equal(53, routes.Length);
        Assert.Equal(49, routes.Count(route => route.RoutePattern.RawText!
            .StartsWith("/v{version:apiVersion}/finance/", StringComparison.OrdinalIgnoreCase)));
        Assert.Equal(4, routes.Count(route => route.RoutePattern.RawText!
            .StartsWith("/v{version:apiVersion}/mobile/portal/", StringComparison.OrdinalIgnoreCase)));
        Assert.All(routes, route =>
        {
            Assert.NotEmpty(route.Metadata.GetOrderedMetadata<IAuthorizeData>());
            Assert.Null(route.Metadata.GetMetadata<IAllowAnonymous>());
            Assert.NotNull(route.Metadata.GetMetadata<ApiVersionMetadata>());
        });
        Assert.Equal(routes.Length, routes.Select(route =>
            (route.RoutePattern.RawText, Assert.Single(route.Metadata.GetRequiredMetadata<IHttpMethodMetadata>().HttpMethods)))
            .Distinct().Count());
    }

    [Fact]
    public void IntegrationEventConsumer_Should_BeSealed()
    {
        Types.InAssembly(PresentationAssembly)
            .That()
            .ImplementInterface(typeof(IConsumer<>))
            .Should()
            .BeSealed()
            .GetResult()
            .ShouldBeSuccessful();
    }

    [Fact]
    public void IntegrationEventConsumer_ShouldHave_NameEndingWith_IntegrationEventConsumer()
    {
        Types.InAssembly(PresentationAssembly)
            .That()
            .ImplementInterface(typeof(IConsumer<>))
            .Should()
            .HaveNameEndingWith("IntegrationEventConsumer")
            .GetResult()
            .ShouldBeSuccessful();
    }
}
