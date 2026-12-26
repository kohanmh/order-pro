using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.MarketingIntel.Application.Experiments.Queries.ListExperiments;

namespace OrderPro.Modules.MarketingIntel.Presentation.Admin;

internal sealed class ListAdminExperiments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("intelligence/admin/automation/experiments", async (
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedName>> result = await sender.Send(new ListExperimentsQuery(searchTerm ?? ""), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.MarketingIntel);
    }
}
