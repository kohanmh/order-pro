using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.ListBriefings;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;
internal sealed class GetAdminBriefings : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/sales-ai/briefings", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedBriefing>> result = await sender.Send(new ListBriefingsQuery(), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
