using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Commands.IssueInvoice;

namespace OrderPro.Modules.Finance.Presentation.Invoices;

internal sealed class PostIssueInvoice : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("finance/invoices", async (
            Request body,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            IReadOnlyList<IssueInvoiceLine> lines = body.Lines
                .Select(x => new IssueInvoiceLine(x.ProductId, x.Quantity, x.UnitPriceMinorUnits))
                .ToList();
            Result<InvoiceOperationResponse> result = await sender.Send(
                new IssueInvoiceCommand(
                    body.CustomerId,
                    body.OrderId,
                    body.Currency,
                    lines,
                    body.IdempotencyKey),
                cancellationToken);
            return result.Match(FinanceHttp.Created, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Write)
        .Produces<Result<InvoiceOperationResponse>>(StatusCodes.Status201Created, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Invoices);
    }

    internal sealed record LineRequest(Guid ProductId, int Quantity, long UnitPriceMinorUnits);

    internal sealed record Request(
        Guid CustomerId,
        Guid OrderId,
        string Currency,
        IReadOnlyList<LineRequest> Lines,
        string IdempotencyKey);
}
