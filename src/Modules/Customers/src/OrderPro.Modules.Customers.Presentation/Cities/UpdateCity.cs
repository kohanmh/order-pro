using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Cities.Commands.Update;

namespace OrderPro.Modules.Customers.Presentation.Cities;

internal sealed class UpdateCity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("cities/{id}", async (int id, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new UpdateCityCommand(id, request.ProvinceId, request.Name);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(
                () => Results.NoContent(),
                ApiResults.Problem
            );
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Cities);
    }

    internal sealed class Request
    {
        public int ProvinceId { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}

