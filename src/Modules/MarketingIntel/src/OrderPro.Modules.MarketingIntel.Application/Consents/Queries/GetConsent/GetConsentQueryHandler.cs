using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.HostReads;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Application.Consents.Queries.ListConsents;
using OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Consents.Queries.GetConsent;

internal sealed class GetConsentQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users,
    IHostDirectory host) : IQueryHandler<GetConsentQuery, ConsentResponse>
{
    public async Task<Result<ConsentResponse>> Handle(GetConsentQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                c.Id,
                c.UserId,
                c.CustomerId,
                c.Destination,
                c.Purpose,
                c.Channel,
                c.Decision,
                c.Source,
                c.Notes,
                c.RecordedAtUtc,
                c.GrantedAtUtc,
                c.RevokedAtUtc
            FROM [marketingintel].[ConsentRecords] AS c
            WHERE c.Id = @Id;
            """;

        ConsentRow? row = await connection.QuerySingleOrDefaultAsync<ConsentRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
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

    private sealed record ConsentRow(
        Guid Id,
        Guid? UserId,
        Guid? CustomerId,
        string Destination,
        string Purpose,
        string Channel,
        string Decision,
        string Source,
        string Notes,
        DateTime RecordedAtUtc,
        DateTime? GrantedAtUtc,
        DateTime? RevokedAtUtc);
}
