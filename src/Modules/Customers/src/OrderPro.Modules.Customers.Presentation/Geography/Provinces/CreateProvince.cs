using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Geography.Provinces;

internal sealed class CreateProvince : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapProvinceApi().MapPost("", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateProvinceCommand(request.CountryId, request.Name, request.Code);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/provinces/{id}", new { id }), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        int CountryId,
        string Name,
        string Code);
}