using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Abstractions.Concurrency;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayments;

namespace OrderPro.Modules.Finance.Presentation.Payments;

internal sealed class GetAdminReversals : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/reversals", async (
            Guid? invoiceId,
            string? cursor,
            int? limit,
            string? searchTerm,
            ISender sender,
            CancellationToken cancellationToken) =>
        {

            Result<FinancePageResponse<PaymentResponse>> result = await sender.Send(
                new GetPaymentsQuery(invoiceId, "Reversal", cursor, limit, searchTerm ?? string.Empty),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Read)
        .Produces<Result<FinancePageResponse<PaymentResponse>>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Payments);
    }
}
