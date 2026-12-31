using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Engagement.Application.Abstractions.Customers;
using OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsages;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscountUsage;

internal sealed class GetAdminDiscountUsageQueryHandler(
    IDiscountLedgerQueryRepository queries,
    ICustomersClient customers)
    : IQueryHandler<GetAdminDiscountUsageQuery, DiscountUsageAdminResponse>
{
    public async Task<Result<DiscountUsageAdminResponse>> Handle(
        GetAdminDiscountUsageQuery request,
        CancellationToken cancellationToken)
    {
        DiscountUsageRow? row = await queries.GetUsageAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<DiscountUsageAdminResponse>(DiscountErrors.UsageNotFound(request.Id));
        }

        IReadOnlyDictionary<Guid, string> customerNames = await customers.GetCustomerNamesAsync(
            [row.CustomerId],
            request.AccessToken,
            cancellationToken);

        return DiscountUsageAdminMapping.Map(row, customerNames);
    }
}
