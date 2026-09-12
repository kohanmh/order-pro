using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Cities.Commands.Create;

namespace OrderPro.Modules.Customers.Presentation.Cities;

internal sealed class CreateCity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("cities", async (Request request, ISender sender) =>
        {
            var command = new CreateCityCommand(request.ProvinceId, request.Name);

            Result<int> result = await sender.Send(command);

            return result.Match(id => Results.Created($"/cities/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Cities);
    }

    internal sealed class Request
    {
        public int ProvinceId { get; set; }
        public string Name { get; set; }
    }
}

