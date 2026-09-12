using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Provinces.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Provinces;

internal sealed class CreateProvince : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("provinces", async (Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new CreateProvinceCommand(request.CountryId, request.Name, request.Code);

            Result<int> result = await sender.Send(command, cancellationToken);

            return result.Match(
                id => Results.Created($"/provinces/{id}", new { id }),
                ApiResults.Problem
            );
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Provinces);
    }

    internal sealed class Request
    {
        public int CountryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}