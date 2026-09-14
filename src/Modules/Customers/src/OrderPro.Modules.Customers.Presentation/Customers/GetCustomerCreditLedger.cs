using OrderPro.BuildingBlocks.Domain;
using OrderPro.BuildingBlocks.Presentation.Endpoints;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomerCreditLedger : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/credit-ledger", async (
            Guid customerId,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<IReadOnlyList<CustomerCreditLedgerResponse>> result =
                await sender.Send(new GetCustomerCreditLedgerQuery(customerId), cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization()
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }
}
