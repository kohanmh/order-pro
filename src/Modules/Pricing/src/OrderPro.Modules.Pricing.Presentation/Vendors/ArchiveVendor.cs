using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.Vendors.Commands.ArchiveVendor;

namespace OrderPro.Modules.Pricing.Presentation.Vendors;

internal sealed class ArchiveVendor : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("pricing/admin/vendors/{id:guid}", async (
            Guid id,
            string? idempotencyKey,
            string? rowVersion,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new ArchiveVendorCommand(
                Id: id,
                RowVersion: rowVersion ?? string.Empty,
                IdempotencyKey: idempotencyKey ?? string.Empty);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.DeleteVendors)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Vendors);
    }
}
