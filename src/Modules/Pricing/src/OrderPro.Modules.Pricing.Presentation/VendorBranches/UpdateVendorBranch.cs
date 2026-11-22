using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.UpdateVendorBranch;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class UpdateVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("pricing/admin/branches/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new UpdateVendorBranchCommand(
                Id: id,
                VendorId: request.VendorId,
                Name: request.Name,
                Code: request.Code,
                IsActive: request.IsActive,
                RowVersion: request.RowVersion,
                IdempotencyKey: request.IdempotencyKey,
                Phone: request.Phone,
                Address: request.Address,
                SupportedPaymentMethodIds: request.SupportedPaymentMethodIds,
                SupportedDeliveryMethodIds: request.SupportedDeliveryMethodIds);

            Result result = await sender.Send(command, cancellationToken);

            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.UpdateVendorBranches)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.VendorBranches);
    }

    internal sealed class Request
    {
        public Guid VendorId { get; init; }
        public string Name { get; init; } = string.Empty;
        public string Code { get; init; } = string.Empty;
        public string? Phone { get; init; }
        public string? Address { get; init; }
        public bool IsActive { get; init; } = true;
        public IReadOnlyList<Guid>? SupportedPaymentMethodIds { get; init; }
        public IReadOnlyList<Guid>? SupportedDeliveryMethodIds { get; init; }
        public string IdempotencyKey { get; init; } = string.Empty;
        public string RowVersion { get; init; } = string.Empty;
    }
}
