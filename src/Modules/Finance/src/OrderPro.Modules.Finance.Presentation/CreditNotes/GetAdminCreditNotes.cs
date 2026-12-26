using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.CreditNotes;
using OrderPro.Modules.Finance.Application.CreditNotes.Queries.GetCreditNotes;

namespace OrderPro.Modules.Finance.Presentation.CreditNotes;

internal sealed class GetAdminCreditNotes : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/credit-notes", async (
            Guid? invoiceId,
            int? page,
            int? pageSize,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CreditNoteResponse>> result = await sender.Send(
                new GetCreditNotesQuery(invoiceId, page ?? 1, pageSize ?? 20, searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<PaginatedResult<CreditNoteResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CreditNotes);
    }
}
