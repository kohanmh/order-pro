using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.CreditNotes;
using OrderPro.Modules.Finance.Application.CreditNotes.Commands.IssueCreditNote;

namespace OrderPro.Modules.Finance.Presentation.CreditNotes;

internal sealed class PostIssueCreditNote : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/admin/invoices/{invoiceId:guid}/credit-notes", async (
            Guid invoiceId,
            Request body,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            if (!CurrentUser.TryGetId(claims, out Guid _))
            {
                return Results.Unauthorized();
            }

            IReadOnlyList<IssueCreditNoteLine> lines = body.Lines
                .Select(x => new IssueCreditNoteLine(
                    x.ProductId,
                    x.Quantity,
                    x.UnitPriceMinorUnits,
                    x.DiscountMinorUnits,
                    x.TaxPercent,
                    x.TaxMinorUnits))
                .ToList();
            Result<CreditNoteResponse> result = await sender.Send(
                new IssueCreditNoteCommand(
                    invoiceId,
                    body.ReturnRequestId,
                    body.Reason,
                    lines,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<CreditNoteResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.CreditNotes);
    }

    internal sealed record LineRequest(
        Guid ProductId,
        int Quantity,
        long UnitPriceMinorUnits,
        long DiscountMinorUnits,
        decimal TaxPercent,
        long TaxMinorUnits);

    internal sealed record Request(
        Guid? ReturnRequestId,
        string Reason,
        IReadOnlyList<LineRequest> Lines,
        string IdempotencyKey);
}
