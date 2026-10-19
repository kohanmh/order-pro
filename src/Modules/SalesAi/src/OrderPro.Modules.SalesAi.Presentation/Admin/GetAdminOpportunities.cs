using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Commands;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;
internal sealed class GetAdminOpportunities : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/opportunities", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedOpportunity>> result = await sender.Send(new ListOpportunitiesQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
