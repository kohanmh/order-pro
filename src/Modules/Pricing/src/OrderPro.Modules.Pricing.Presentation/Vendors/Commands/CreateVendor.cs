using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.CreateVendor;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class CreateVendor : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/vendors", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateVendorCommand(
                Name: request.Name,
                Code: request.Code,
                IdempotencyKey: request.IdempotencyKey,
                Phone: request.Phone,
                Address: request.Address,
                EconomicCode: request.EconomicCode,
                ImagePath: request.ImagePath,
                IsActive: request.IsActive);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/pricing/admin/vendors/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateVendors)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }

    internal sealed class Request
    {
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string? Phone { get; init; }
        public string? Address { get; init; }
        public string? EconomicCode { get; init; }
        public string? ImagePath { get; init; }
        public bool IsActive { get; init; } = true;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
