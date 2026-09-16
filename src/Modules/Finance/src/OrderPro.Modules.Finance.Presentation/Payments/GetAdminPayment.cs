using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Finance.Application.Invoices;
using OrderPro.Modules.Finance.Application.Invoices.Queries.GetPayment;

namespace OrderPro.Modules.Finance.Presentation.Payments;

internal sealed class GetAdminPayment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("finance/admin/payments/{id:guid}", async (
            Guid id,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.IsFinanceAdmin(claims))
            {
                return Results.Forbid();
            }

            Result<PaymentResponse> result = await sender.Send(new GetPaymentQuery(id), cancellationToken);
            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .Produces<Result<PaymentResponse>>(StatusCodes.Status200OK, "application/json")
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Payments);
    }
}
