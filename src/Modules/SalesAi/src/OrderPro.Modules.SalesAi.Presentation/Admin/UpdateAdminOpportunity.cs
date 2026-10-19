using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.UpdateSalesOpportunity;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.GetSalesOpportunity;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class UpdateAdminOpportunity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("intelligence/admin/sales-ai/opportunities/{id:guid}", async (
            Guid id,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result result = await sender.Send(
                new UpdateSalesOpportunityCommand(
                    id,
                    RequiredId(request.CustomerId, request.Customer),
                    OptionalId(request.ProductId, request.Product),
                    request.Title,
                    request.Score,
                    OptionalId(request.StoreId, request.Store),
                    OptionalId(request.UserId, request.User),
                    request.Reason,
                    request.Source,
                    request.OpportunityType,
                    request.MetadataJson,
                    request.ExpiresAtUtc),
                cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public SalesOpportunityNamedRef? Customer { get; init; }
        public Guid? StoreId { get; init; }
        public SalesOpportunityNamedRef? Store { get; init; }
        public Guid? UserId { get; init; }
        public SalesOpportunityNamedRef? User { get; init; }
        public Guid? ProductId { get; init; }
        public SalesOpportunityNamedRef? Product { get; init; }
        public string? OpportunityType { get; init; }
        public string Title { get; init; } = string.Empty;
        public string? Reason { get; init; }
        public decimal Score { get; init; }
        public string? MetadataJson { get; init; }
        public string? Source { get; init; }
        public DateTime? ExpiresAtUtc { get; init; }
    }

    private static Guid RequiredId(Guid id, SalesOpportunityNamedRef? named) =>
        id != Guid.Empty ? id : named?.Id ?? Guid.Empty;

    private static Guid? OptionalId(Guid? id, SalesOpportunityNamedRef? named)
    {
        if (id is Guid value && value != Guid.Empty)
        {
            return value;
        }

        if (named is { Id: var namedId } && namedId != Guid.Empty)
        {
            return namedId;
        }

        return null;
    }
}
