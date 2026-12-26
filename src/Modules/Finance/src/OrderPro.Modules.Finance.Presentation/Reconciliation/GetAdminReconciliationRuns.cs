using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Reconciliation.Commands.StartReconciliationRun;
using OrderPro.Modules.Finance.Application.Reconciliation.Queries.GetReconciliationRuns;

namespace OrderPro.Modules.Finance.Presentation.Reconciliation;

internal sealed class GetAdminReconciliationRuns : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/reconciliation/runs", async (
            int? page,
            int? pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<ReconciliationRunResponse>> result = await sender.Send(
                new GetReconciliationRunsQuery(page ?? 1, pageSize ?? 25, searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.ReconciliationRead)
        .Produces<Result<PaginatedResult<ReconciliationRunResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Reconciliation);
    }
}
