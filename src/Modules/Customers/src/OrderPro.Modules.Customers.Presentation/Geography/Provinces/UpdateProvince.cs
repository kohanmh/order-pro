using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Geography.Provinces.Commands.Update;

namespace OrderPro.Modules.Customers.Presentation.Geography.Provinces;

internal sealed class UpdateProvince : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapProvinceApi().MapPut("{id:int}", async (int id, Request request, ISender sender, CancellationToken cancellationToken) =>
        {
            var command = new UpdateProvinceCommand(id, request.CountryId, request.Name, request.Code);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        });
    }

    internal sealed class Request
    {
        public int CountryId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }
}