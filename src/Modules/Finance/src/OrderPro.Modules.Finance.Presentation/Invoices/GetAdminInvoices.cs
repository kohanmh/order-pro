using System.Security.Claims;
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
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            Result<FinancePageResponse<InvoiceResponse>> result = await sender.Send(
                new GetInvoicesQuery(customerId, status, cursor, limit),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<FinancePageResponse<InvoiceResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Invoices);
    }
}
