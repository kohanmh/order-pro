using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Geography.Cities;

internal sealed class CreateCity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCityApi().MapPost("", async (Request request, ISender sender) =>
        {
            var command = new CreateCityCommand(request.ProvinceId, request.Name);

            Result<int> result = await sender.Send(command);

            return result.Match(id => Results.Created($"/cities/{id}", new { id }), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        int ProvinceId,
        string Name);
}

