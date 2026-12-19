using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Delete;

namespace OrderPro.Modules.Customers.Presentation.Geography.Provinces;

internal sealed class DeleteProvince : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapProvinceApi().MapDelete("{id:int}", async (int id, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new DeleteProvinceCommand(id);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }
}