using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.ReversePayment;

namespace OrderPro.Modules.Finance.Presentation.Payments;

internal sealed class PostReversePayment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/invoices/{invoiceId:guid}/payments/{paymentId:guid}/reversals", async (
            Guid invoiceId,
            Guid paymentId,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            Result<InvoiceOperationResponse> result = await sender.Send(
                new ReversePaymentCommand(
                    invoiceId,
                    paymentId,
                    body.AmountMinorUnits,
                    body.Reason,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(FinanceHttp.Created, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<InvoiceOperationResponse>>(StatusCodes.Status201Created, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Payments);
    }

    internal sealed record Request(long AmountMinorUnits, string Reason, string IdempotencyKey);
}
