using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

namespace OrderPro.Modules.Customers.Presentation.Provinces;

internal sealed class GetProvinces : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapProvinceApi().MapGet("", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ProvinceResponse>> result = await sender.Send(new GetProvincesQuery(), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        });
    }
}