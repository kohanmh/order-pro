using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class CreateOpportunity : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("sales-ai/opportunities", async (
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await sender.Send(
                new OpenSalesOpportunityCommand(request.CustomerId, request.ProductId, request.Title, request.Score),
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
        public Guid? ProductId { get; init; }
        public string Title { get; init; } = string.Empty;
        public decimal Score { get; init; }
    }
}
