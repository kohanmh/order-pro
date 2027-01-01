using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Decisions.Queries.ListDecisions;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;
internal sealed class GetAdminDecisions : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/decisions", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedDecision>> result = await sender.Send(new ListDecisionsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
