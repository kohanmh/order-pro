using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.ListJourneyRuns;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.JourneyRuns.Queries.GetJourneyRun;

internal sealed class GetJourneyRunQueryHandler(
    IJourneyRunsQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetJourneyRunQuery, JourneyRunResponse>
{
    public async Task<Result<JourneyRunResponse>> Handle(GetJourneyRunQuery request, CancellationToken cancellationToken)
    {
        GetJourneyRunRow? row = await queries.GetJourneyRunAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<JourneyRunResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync([row.UserId], cancellationToken);
        IReadOnlyDictionary<Guid, string> customerNames = await ListJourneyRunsQueryHandler.LoadCustomerNamesAsync(
            host,
            row.CustomerId is Guid customerId ? [customerId] : [],
            cancellationToken);

        return new JourneyRunResponse(
            row.Id,
            ListJourneyRunsQueryHandler.Named(row.UserId, userNames),
            new JourneyRunNamedRef(row.JourneyId, row.JourneyName ?? string.Empty),
            ListJourneyRunsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            row.Status,
            row.Step,
            row.WaitUntilUtc,
            row.ContextJson,
            row.CreatedAtUtc,
            row.UpdatedAtUtc);
    }
}
