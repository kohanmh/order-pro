using Asp.Versioning;
using Asp.Versioning.Builder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Versioning;
using OrderPro.Modules.Ordering.Domain.Carts;
using OrderPro.Modules.Ordering.Presentation;
using OrderPro.Modules.Ordering.Presentation.Carts;

namespace OrderPro.Modules.Ordering.ContractTests;

public sealed class AddCartAuthorizationTests
{
    [Fact]
    public void Token_without_customer_carts_write_is_not_authorized()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Services.AddApiVersioningConfiguration();
        builder.Services.AddSingleton<ISender>(_ => null!);
        WebApplication app = builder.Build();
        ApiVersionSet versionSet = app.NewApiVersionSet().HasApiVersion(new ApiVersion(1, 0)).Build();
        RouteGroupBuilder group = app.MapGroup(string.Empty).WithApiVersionSet(versionSet);
        new AddCartItem().MapEndpoint(group);
        new AddProductsToCart().MapEndpoint(group);

        AssertPolicy(app, "ordering/carts/{id:guid}/items");
        AssertPolicy(app, "ordering/carts/add-products");
    }

    [Fact]
    public void Stock_and_permission_failures_are_not_internal_server_errors()
    {
        Assert.Equal(StatusCodes.Status400BadRequest, Status(CartErrors.InsufficientStock));
        Assert.Equal(StatusCodes.Status403Forbidden, Status(CartErrors.InventoryForbidden));
        Assert.Equal(StatusCodes.Status400BadRequest, Status(CartErrors.OfferUnavailable));
        Assert.NotEqual(StatusCodes.Status500InternalServerError, Status(CartErrors.InsufficientStock));
    }

    private static void AssertPolicy(WebApplication app, string route)
    {
        RouteEndpoint endpoint = ((IEndpointRouteBuilder)app).DataSources
            .SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>()
            .Single(item => item.RoutePattern.RawText?.Contains(route, StringComparison.Ordinal) == true);
        AuthorizeAttribute authorization = endpoint.Metadata.GetMetadata<AuthorizeAttribute>()!;
        Assert.Equal(Permissions.CustomerCartsWrite, authorization.Policy);
    }

    private static int? Status(Error error)
    {
        IResult http = ApiResults.Problem(Result.Failure(error));
        return (http as IStatusCodeHttpResult)?.StatusCode;
    }
}
