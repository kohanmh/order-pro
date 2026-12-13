using MediatR;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Customers.Application.Stores.Queries.SuggestStoreAddress;

namespace OrderPro.Modules.Customers.Presentation.Me;

internal sealed class SuggestStoreAddress : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("me/stores/address-suggestion", async (
            decimal latitude,
            decimal longitude,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<string> result = await sender.Send(
                new SuggestStoreAddressQuery(latitude, longitude), cancellationToken);

            return result.Match(
                address => Results.Ok(new { address }),
                failure => failure.Error.Code == "Stores.AddressLookupUnavailable"
                    ? Results.Problem(
                        statusCode: StatusCodes.Status503ServiceUnavailable,
                        title: failure.Error.Code,
                        detail: failure.Error.Description)
                    : ApiResults.Problem(failure));
        })
        .RequireAuthorization(Permissions.CustomerProfileRead)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Me);
    }
}
