using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoreOptions : IEndpoint
{
    internal const string Route = "stores/options";
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet(Route, async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreOptionResponse>> result =
                await sender.Send(new GetStoreOptionsQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Stores);
    }
}
