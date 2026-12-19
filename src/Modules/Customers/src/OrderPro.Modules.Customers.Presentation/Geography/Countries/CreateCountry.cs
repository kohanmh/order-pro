using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Geography.Countries.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Geography.Countries;

internal sealed class CreateCountry : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapCountryApi().MapPost("", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateCountryCommand(request.Name, request.Code);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/countries/{id}", new { id }), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}