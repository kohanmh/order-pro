using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Countries.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Countries;

internal sealed class CreateCountry : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("countries", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateCountryCommand(request.Name, request.Code);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/countries/{id}", new { id }),
                ApiResults.Problem
            );
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Countries);
    }

    internal sealed class Request
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}