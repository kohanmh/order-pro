using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Presentation.Results;
using MediatR;
using OrderPro.Modules.Customers.Application.Customers.Queries.GetCustomerCreditLedger;
using OrderPro.Modules.Customers.Presentation;

namespace OrderPro.Modules.Customers.Presentation.Customers;

internal sealed class GetCustomerCreditLedger : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("customers/{customerId:guid}/credit-ledger", async (
            Guid customerId,
            [AsParameters] LedgerRequest request,
            ISender sender,
            CancellationToken cancellationToken) =>
        {
            Result<PaginatedResult<CustomerCreditLedgerResponse>> result =
                await sender.Send(
                    new GetCustomerCreditLedgerQuery(
                        customerId,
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

        app.MapGet("customers/credit-ledger", async (
            [AsParameters] AdminLedgerRequest request,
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

    internal sealed class LedgerRequest
    {
        public int Page { get; init; } = 1;
        public int? PageSize { get; init; } = 20;
        public string? ChangeType { get; init; }
        public string? OrderNumber { get; init; }
        public DateTime? FromUtc { get; init; }
        public DateTime? ToUtc { get; init; }
    }

    internal sealed class AdminLedgerRequest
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
