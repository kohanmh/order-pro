using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.AcknowledgeReconciliationIssue;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Presentation.Reconciliation;

internal sealed class PostAdminAcknowledgeReconciliationIssue : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/reconciliation/issues/{issueId:guid}/acknowledge", async (
            Guid issueId,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid actorId))
            {
                return Results.Unauthorized();
            }

            Result<ReconciliationIssueDetailResponse> result = await sender.Send(
                new AcknowledgeReconciliationIssueCommand(
                    issueId,
                    actorId,
                    body.Note,
                    body.RowVersion),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReconciliationWrite)
        .Produces<Result<ReconciliationIssueDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reconciliation);
    }

    internal sealed record Request(string RowVersion, string? Note);
}
