using System.Security.Claims;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.AdjustCustomerCredit;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class AdjustCustomerCredit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/credit-adjustments", async (
            Guid customerId,
            Request request,
            ClaimsPrincipal claims,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            if (!CurrentUser.TryGetId(claims, out Guid userId))
            {
                return Results.Unauthorized();
            }

            var command = new AdjustCustomerCreditCommand(
                userId,
                customerId,
                request.TargetBalance,
                request.Description,
                request.IdempotencyKey);

            Result result = await sender.Send(command, cancellationToken);
            return result.Match(() => Results.NoContent(), ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Credit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public decimal TargetBalance { get; init; }
        public string Description { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
