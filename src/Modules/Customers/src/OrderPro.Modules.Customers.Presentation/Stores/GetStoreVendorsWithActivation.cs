using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Queries.GetStoreVendorsWithActivation;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Stores;

internal sealed class GetStoreVendorsWithActivation : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapStoreApi().MapGet("{storeId:guid}/vendors", async (
            Guid storeId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<StoreVendorWithActivationResponse>> result =
                await sender.Send(new GetStoreVendorsWithActivationQuery(storeId, searchTerm ?? ""), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CustomerProfileRead);
    }
}
