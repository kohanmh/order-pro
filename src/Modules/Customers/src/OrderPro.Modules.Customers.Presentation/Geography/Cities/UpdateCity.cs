using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Update;

namespace OrderPro.Modules.Customers.Presentation.Geography.Cities;

internal sealed class UpdateCity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCityApi().MapPut("{id:int}", async (int id, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new UpdateCityCommand(id, request.ProvinceId, request.Name);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed record Request(
        int ProvinceId,
        string Name);
}

