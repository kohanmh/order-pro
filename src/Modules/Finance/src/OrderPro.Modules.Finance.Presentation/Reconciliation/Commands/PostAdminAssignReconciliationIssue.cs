using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.AssignReconciliationIssue;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Presentation.Reconciliation;

internal sealed class PostAdminAssignReconciliationIssue : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/reconciliation/issues/{issueId:guid}/assign", async (
            Guid issueId,
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ReconciliationIssueDetailResponse> result = await sender.Send(
                new AssignReconciliationIssueCommand(
                    issueId,
                    body.AssigneeId,
                    body.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReconciliationWrite)
        .Produces<Result<ReconciliationIssueDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reconciliation);
    }

    internal sealed record Request(Guid AssigneeId, string RowVersion);
}
