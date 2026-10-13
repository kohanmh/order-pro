using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.ExportReconciliationRun;

namespace OrderPro.Modules.Finance.Presentation.Reconciliation;

internal sealed class GetAdminReconciliationRunExport : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/reconciliation/runs/{runId:guid}/export", async (
            Guid runId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<ReconciliationExportResponse> result =
                await sender.Send(new ExportReconciliationRunQuery(runId), cancellationToken);
            return result.Match(
                export => Results.File(export.Content, export.ContentType, export.FileName),
                ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReconciliationRead)
        .Produces(StatusCodes.Status200OK, contentType: "text/csv")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reconciliation);
    }
}
