using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using OrderPro.Modules.Ordering.Application.Orders.Queries.GetDiscountCommitIssues;

namespace OrderPro.Modules.Ordering.Presentation.Orders;

internal sealed class GetDiscountCommitIssues : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("ordering/admin/discount-commit-issues", async (
            int? limit,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<DiscountCommitIssueResponse>> result = await sender.Send(
                new GetDiscountCommitIssuesQuery(limit ?? 50), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ManageOrdering)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Orders);
    }
}
