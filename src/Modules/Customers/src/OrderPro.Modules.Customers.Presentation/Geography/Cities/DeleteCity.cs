using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Cities.Commands.Delete;

namespace OrderPro.Modules.Customers.Presentation.Geography.Cities;


internal sealed class DeleteCity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCityApi().MapDelete("{id:int}", async (int id, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new DeleteCityCommand(id);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}

