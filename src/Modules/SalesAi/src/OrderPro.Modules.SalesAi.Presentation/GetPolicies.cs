using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;
using MediatR;

namespace OrderPro.Modules.SalesAi.Presentation;

internal sealed class GetPolicies : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("sales-ai/policies", async (ISender sender, CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<ListedPolicy>> result = await sender.Send(
                new ListPoliciesQuery(ActiveOnly: true),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.WriteVisits)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.SalesAi);
    }
}
