using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Catalog.Application.Products.Commands.RepairProductsWithoutCategory;
using OrderPro.Modules.Catalog.Application.Products.Queries.GetProductsWithoutCategory;

namespace OrderPro.Modules.Catalog.Presentation.Maintenance;

internal sealed class RepairProductsWithoutCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("catalog/admin/maintenance/products-without-category", async (
            Request? request,
            string? action,
            Guid? categoryId,
            int? expectedCount,
            string? snapshotToken,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new RepairProductsWithoutCategoryCommand(
                Action: request?.Action ?? action ?? string.Empty,
                CategoryId: request?.CategoryId ?? categoryId,
                ExpectedCount: request?.ExpectedCount ?? expectedCount,
                SnapshotToken: request?.SnapshotToken ?? snapshotToken);

            Result<ProductCategoryAuditResponse> result =
                await sender.Send(command, cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Maintenance);
    }

    internal sealed class Request
    {
        public string Action { get; init; } = string.Empty;
        public Guid? CategoryId { get; init; }
        public int? ExpectedCount { get; init; }
        public string? SnapshotToken { get; init; }
    }
}
