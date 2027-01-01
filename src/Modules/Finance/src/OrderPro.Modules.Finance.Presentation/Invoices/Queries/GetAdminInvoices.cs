using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetInvoices;

namespace OrderPro.Modules.Finance.Presentation.Invoices;

internal sealed class GetAdminInvoices : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/invoices", async (
            Guid? customerId,
            string? status,
            string? cursor,
            int? limit,
            string? searchTerm,
            DateTime? issuedFromUtc,
            DateTime? issuedToUtc,
            ISender sender,
            CancellationToken cancellationToken) =>
        {

            Result<FinancePageResponse<InvoiceResponse>> result = await sender.Send(
                new GetInvoicesQuery(customerId, status, cursor, limit, searchTerm ?? string.Empty, issuedFromUtc, issuedToUtc),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<FinancePageResponse<InvoiceResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Invoices);
    }
}
