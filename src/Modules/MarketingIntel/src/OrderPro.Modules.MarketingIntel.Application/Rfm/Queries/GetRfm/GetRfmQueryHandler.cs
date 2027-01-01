using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries;
using OrderPro.Modules.MarketingIntel.Application.Rfm.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.ListRfm;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Rfm.Queries.GetRfm;

internal sealed class GetRfmQueryHandler(
    IRfmQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetRfmQuery, RfmResponse>
{
    public async Task<Result<RfmResponse>> Handle(GetRfmQuery request, CancellationToken cancellationToken)
    {
        GetRfmRow? row = await queries.GetRfmAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<RfmResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> customerNames = await ListRfmQueryHandler.LoadCustomerNamesAsync(
            host,
            [row.CustomerId],
            cancellationToken);
        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [],
            cancellationToken);

        return new RfmResponse(
            row.Id,
            ListRfmQueryHandler.Named(row.CustomerId, customerNames),
            ListRfmQueryHandler.NamedOrNull(row.UserId, userNames),
            row.RecencyDays,
            row.Frequency,
            row.Monetary,
            row.RScore,
            row.FScore,
            row.MScore,
            row.SegmentLabel,
            row.ComputedAtUtc);
    }
}
