using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Update;

namespace OrderPro.Modules.Customers.Presentation.Geography.Countries;

internal sealed class UpdateCountry : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCountryApi().MapPut("{id:int}", async (int id, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new UpdateCountryCommand(id, request.Name, request.Code);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}