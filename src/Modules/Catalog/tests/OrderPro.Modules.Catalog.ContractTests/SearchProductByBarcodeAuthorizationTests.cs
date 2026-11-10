using Asp.Versioning;
using Asp.Versioning.Builder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Catalog.Application.Abstractions.FieldSales;
using OrderPro.Modules.Catalog.Application.Abstractions.Pricing;
using OrderPro.Modules.Catalog.Presentation;
using OrderPro.Modules.Catalog.Presentation.Products;

namespace OrderPro.Modules.Catalog.ContractTests;

public sealed class SearchProductByBarcodeAuthorizationTests
{
    [Fact]
    public void Token_without_customer_catalog_read_is_not_authorized()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioningConfiguration();
        builder.Services.AddSingleton<IVisitorSalesScopeClient>(_ => null!);
        builder.Services.AddSingleton<IVendorProductCatalogClient>(_ => null!);
        builder.Services.AddSingleton<ISender>(_ => null!);
        WebApplication app = builder.Build();
        ApiVersionSet versionSet = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        new SearchProductByBarcode().MapEndpoint(app.MapGroup(string.Empty).WithApiVersionSet(versionSet));

        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(item => item.RoutePattern.RawText?.Contains("catalog/barcode-search", StringComparison.Ordinal) == true);
        AuthorizeAttribute authorization = endpoint.Metadata.GetMetadata<AuthorizeAttribute>()!;

        Assert.Equal(Permissions.CustomerCatalogRead, authorization.Policy);
    }
}
