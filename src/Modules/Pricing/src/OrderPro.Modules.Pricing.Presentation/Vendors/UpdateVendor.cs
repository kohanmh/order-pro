using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.UpdateVendor;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class UpdateVendor : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("pricing/admin/vendors/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateVendorCommand(
                Id: id,
                Name: request.Name,
                Code: request.Code,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                Phone: request.Phone,
                Address: request.Address,
                EconomicCode: request.EconomicCode,
                ImagePath: request.ImagePath);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateVendors)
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
        public string RowVersion { get; init; } = string.Empty;
    }
}
