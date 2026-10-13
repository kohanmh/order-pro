using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRun;

namespace OrderPro.Modules.Finance.Presentation.Reconciliation;

internal sealed class GetAdminReconciliationRun : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/reconciliation/runs/{runId:guid}", async (
            Guid runId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ReconciliationRunDetailResponse> result =
                await sender.Send(new GetReconciliationRunQuery(runId), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReconciliationRead)
        .Produces<Result<ReconciliationRunDetailResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reconciliation);
    }
}
