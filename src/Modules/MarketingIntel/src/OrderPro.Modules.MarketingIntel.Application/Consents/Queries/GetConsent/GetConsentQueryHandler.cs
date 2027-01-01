using OrderPro.Modules.MarketingIntel.Application.Consents.Queries;
using OrderPro.Modules.MarketingIntel.Application.Consents.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;

internal sealed class GetConsentQueryHandler(
    IConsentsQueryRepository queries,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetConsentQuery, ConsentResponse>
{
    public async Task<Result<ConsentResponse>> Handle(GetConsentQuery request, CancellationToken cancellationToken)
    {
        GetConsentRow? row = await queries.GetConsentAsync(request.Id, cancellationToken);
        if (row is null)
        {
            return Result.Failure<ConsentResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> userNames = await users.GetUserNamesAsync(
            row.UserId is Guid userId && userId != Guid.Empty ? [userId] : [],
            cancellationToken);

        Dictionary<Guid, string> customerNames = [];
        if (row.CustomerId is Guid customerId && customerId != Guid.Empty)
        {
            HostCustomerResponse? customer = await host.GetCustomerAsync(customerId, cancellationToken);
            customerNames[customerId] = customer?.Name ?? string.Empty;
        }

        return new ConsentResponse(
            row.Id,
            ListConsentsQueryHandler.NamedOrNull(row.UserId, userNames),
            ListConsentsQueryHandler.NamedOrNull(row.CustomerId, customerNames),
            row.Destination,
            row.Purpose,
            row.Channel,
            row.Decision,
            row.Source,
            row.Notes,
            row.RecordedAtUtc,
            row.GrantedAtUtc,
            row.RevokedAtUtc);
    }
}
