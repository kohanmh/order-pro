using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateAdminOpportunity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("intelligence/admin/sales-ai/opportunities", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new OpenSalesOpportunityCommand(
                    request.CustomerId,
                    request.ProductId,
                    request.Title,
                    request.Score,
                    request.StoreId,
                    request.UserId,
                    request.Reason,
                    request.Source,
                    request.OpportunityType,
                    request.MetadataJson,
                    request.ExpiresAtUtc),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid? StoreId { get; init; }
        public Guid? UserId { get; init; }
        public Guid? ProductId { get; init; }
        public string? OpportunityType { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Reason { get; init; }
        public decimal Score { get; init; }
        public string? MetadataJson { get; init; }
        public string? Source { get; init; }
        public DateTime? ExpiresAtUtc { get; init; }
    }
}
