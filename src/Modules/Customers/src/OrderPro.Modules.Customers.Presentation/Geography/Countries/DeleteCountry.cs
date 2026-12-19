using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Delete;

namespace OrderPro.Modules.Customers.Presentation.Geography.Countries;

internal sealed class DeleteCountry : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCountryApi().MapDelete("{id:int}", async (int id, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new DeleteCountryCommand(id);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}