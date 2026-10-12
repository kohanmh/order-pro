using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Commands.SetCustomerCreditLimit;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class SetCustomerCreditLimit : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("customers/{customerId:guid}/credit-limit", async (
            Guid customerId,
            Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            var command = new SetCustomerCreditLimitCommand(
                customerId,
                request.CreditLimit,
                request.RowVersion,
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
        public decimal CreditLimit { get; init; }
        public string RowVersion { get; init; } = string.Empty;
        public string IdempotencyKey { get; init; } = string.Empty;
    }
}
