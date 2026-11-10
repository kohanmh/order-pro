using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;
using MediatR;
using System.Security.Claims;
using OrderPro.BuildingBlocks.Infrastructure.Authentication;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateOpportunity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/opportunities", async (
            Request request,
            ClaimsPrincipal claims,
            ICustomerDirectoryClient customers,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!await customers.CanAccessStoreAsync(request.CustomerId, request.StoreId, cancellationToken))
            {
                return Results.Forbid();
            }

            Result<Guid> result = await sender.Send(
                new OpenSalesOpportunityCommand(
                    request.CustomerId,
                    request.ProductId,
                    request.Title,
                    request.Score,
                    request.StoreId,
                    claims.GetUserId(),
                    request.Reason,
                    request.Source,
                    request.OpportunityType,
                    request.MetadataJson),
                cancellationToken);
            return result.Match(id => Results.Ok(new { id }), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }

    internal sealed class Request
    {
        public Guid CustomerId { get; init; }
        public Guid? ProductId { get; init; }
        public string Title { get; init; } = string.Empty;
        public decimal Score { get; init; }
        public Guid StoreId { get; init; }
        public string? Reason { get; init; }
        public string? Source { get; init; }
        public string? OpportunityType { get; init; }
        public string? MetadataJson { get; init; }
    }
}
