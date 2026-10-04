using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreOptions;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoreOptions : IEndpoint
{
    internal const string Route = "stores/options";

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("options", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreOptionResponse>> result =
                await sender.Send(new GetStoreOptionsQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }
}
