using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Pricing.Application.VendorBranches.Commands.CreateVendorBranch;

namespace OrderPro.Modules.Pricing.Presentation.VendorBranches;

internal sealed class CreateVendorBranch : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("pricing/admin/branches", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new CreateVendorBranchCommand(
                VendorId: request.VendorId,
                Name: request.Name,
                Code: request.Code,
                IdempotencyKey: request.IdempotencyKey,
                Phone: request.Phone,
                Address: request.Address,
                IsActive: request.IsActive,
                SupportedPaymentMethodIds: request.SupportedPaymentMethodIds,
                SupportedDeliveryMethodIds: request.SupportedDeliveryMethodIds);

            Result<Guid> result = await sender.Send(command, cancellationToken);

            return result.Match(id => Results.Created($"/pricing/admin/branches/{id}", new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.CreateVendorBranches)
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
    }
}
