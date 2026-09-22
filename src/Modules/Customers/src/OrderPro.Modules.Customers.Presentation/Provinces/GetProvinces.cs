using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Provinces.Queries.GetProvinces;

namespace OrderPro.Modules.Customers.Presentation.Provinces;

internal sealed class GetProvinces : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapProvinceApi().MapGet("", async (
            int page,
            int pageSize,
            int? countryId,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ProvinceResponse>> result = await sender.Send(
                new GetProvincesQuery(page, pageSize, countryId, searchTerm ?? ""),
                cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .Produces<Result<PaginatedResult<ProvinceResponse>>>(StatusCodes.Status200OK, "application/json");
    }
}
