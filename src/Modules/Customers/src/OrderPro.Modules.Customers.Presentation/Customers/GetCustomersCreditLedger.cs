using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomersCreditLedger : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/credit-ledger", async (
            [AsParameters] Request request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CustomerCreditLedgerResponse>> result =
                await sender.Send(
                    new GetCustomerCreditLedgerQuery(
                        request.CustomerId,
                        request.Page,
                        request.PageSize ?? 20,
                        request.ChangeType,
                        request.OrderNumber,
                        request.FromUtc,
                        request.ToUtc),
                    cancellationToken);

            return result.Match(Results.Ok, ApiResults.Problem);
        })
        .RequireAuthorization(Permissions.Credit)
        .HasApiVersion(ApiVersions.V1)
        .WithTags(Tags.Customers);
    }

    internal sealed class Request
    {
        public Guid? CustomerId { get; init; }
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 20;
        public string? ChangeType { get; init; }
        public string? OrderNumber { get; init; }
        public DateTime? FromUtc { get; init; }
        public DateTime? ToUtc { get; init; }
    }
}
