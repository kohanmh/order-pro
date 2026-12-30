using OrderPro.BuildingBlocks.Presentation.Versioning;
using Asp.Versioning;
using Asp.Versioning.Builder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.Modules.Catalog.Presentation;
using OrderPro.Modules.Catalog.Presentation.Products;
using OrderPro.Modules.Catalog.Presentation.Wishlist;
using OrderPro.Modules.FieldSales.PublicApi;
using OrderPro.Modules.Pricing.PublicApi;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class GetProductAuthorizationTests
{
    [Fact]
    public void Token_without_customer_catalog_read_is_not_authorized()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioningConfiguration();
        builder.Services.AddSingleton<IFieldSalesApi>(_ => null!);
        builder.Services.AddSingleton<IPricingQueryApi>(_ => null!);
        builder.Services.AddSingleton<ISender>(_ => null!);
        WebApplication app = builder.Build();
        ApiVersionSet versionSet = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new GetProduct().MapEndpoint(app.MapGroup(string.Empty).WithApiVersionSet(versionSet));

        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(item => item.RoutePattern.RawText?.Contains("catalog/products/{id:guid}", StringComparison.Ordinal) == true);
        AuthorizeAttribute authorization = endpoint.Metadata.GetMetadata<AuthorizeAttribute>()!;

        Assert.Equal(Permissions.CustomerCatalogRead, authorization.Policy);
    }

    [Fact]
    public void Admin_wishlist_requires_default_authentication_and_wishlist_permission()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioningConfiguration();
        builder.Services.AddSingleton<ISender>(_ => null!);
        WebApplication app = builder.Build();
        ApiVersionSet versionSet = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new GetAdminWishlistItems().MapEndpoint(app.MapGroup(string.Empty).WithApiVersionSet(versionSet));

        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single();
        IReadOnlyList<IAuthorizeData> authorization = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>();

        Assert.Contains(authorization, entry => string.IsNullOrEmpty(entry.Policy));
        Assert.Contains(authorization, entry => entry.Policy == Permissions.ReadWishlist);
        Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
    }
}
