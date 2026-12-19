using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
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

    internal sealed record Request(
        decimal CreditLimit,
        string RowVersion,
        string IdempotencyKey);
}
