using System.Data.Common;
using Dapper;
using System.Text.Json;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Engagement.Application.Abstractions.Pricing;
using OrderPro.Modules.Engagement.Domain.Discounts;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Engagement.Application.Discounts.Queries.GetAdminDiscounts;

internal sealed class GetAdminDiscountsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IDateTimeProvider clock,
    IDiscountAudienceDirectory directory,
    IPricingClient pricing)
    : IQueryHandler<GetAdminDiscountsQuery, PaginatedResult<GetAdminDiscountsResponse>>
{
    public async Task<Result<PaginatedResult<GetAdminDiscountsResponse>>> Handle(
        GetAdminDiscountsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);

        // A scheme with no vendor row applies to every vendor, so a vendor filter keeps it.
        const string statusSql = """
            CASE WHEN d.IsActive = 0 THEN 'inactive'
                 WHEN d.EndsAtUtc < @Now THEN 'ended'
                 WHEN d.StartsAtUtc > @Now THEN 'scheduled'
                 ELSE 'running' END
            """;
        string filterSql =
            $"""
            FROM [engagement].Discounts AS d
            CROSS APPLY (SELECT {statusSql} AS PlanStatus) st
            WHERE (@PlanStatus IS NULL OR st.PlanStatus = @PlanStatus)
                AND (@Search IS NULL OR @Search = ''
                    OR d.Name LIKE '%' + @Search + '%'
                    OR d.Code LIKE '%' + @Search + '%')
                AND (@Category IS NULL OR d.Category = @Category)
                AND (@IsActive IS NULL OR d.IsActive = @IsActive)
                AND (@ActiveFromUtc IS NULL OR d.EndsAtUtc IS NULL OR d.EndsAtUtc >= @ActiveFromUtc)
                AND (@ActiveToUtc IS NULL OR d.StartsAtUtc IS NULL OR d.StartsAtUtc <= @ActiveToUtc)
                AND (@VendorId IS NULL
                    OR NOT EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id)
                    OR EXISTS (
                        SELECT 1
                        FROM [engagement].DiscountVendors AS v
                        WHERE v.DiscountId = d.Id AND v.VendorId = @VendorId))
            """;

        var filter = new DynamicParameters(new
        {
            Search = term,
            Category = request.Category?.ToString(),
            request.IsActive,
            request.ActiveFromUtc,
            request.ActiveToUtc,
            request.VendorId,
            Now = clock.UtcNow,
            PlanStatus = string.IsNullOrWhiteSpace(request.PlanStatus) ? null : request.PlanStatus.Trim(),
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        });

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        bool volume = request.Category == DiscountCategory.Volume;
        if (volume && request.CustomerCode is not null)
        {
            if (string.IsNullOrWhiteSpace(request.CustomerCode))
            {
                return new PaginatedResult<GetAdminDiscountsResponse>([], page, pageSize, 0);
            }

            // SQL fragments are constants or whitelist values; filter values stay Dapper parameters.
#pragma warning disable S2077
            IEnumerable<Guid> ids = await connection.QueryAsync<Guid>(new CommandDefinition(
                $"SELECT d.Id {filterSql}", filter, cancellationToken: cancellationToken));
#pragma warning restore S2077
            DiscountScope[] candidates = await AdminDiscountScopes.LoadAsync(connection, ids, cancellationToken);
            IReadOnlyDictionary<Guid, int> matches = await directory.CountAsync(candidates, request.CustomerCode.Trim(), cancellationToken);
            filter.Add("Matches", JsonSerializer.Serialize(matches.Keys));
            filterSql += " AND d.Id IN (SELECT Id FROM OPENJSON(@Matches) WITH (Id uniqueidentifier '$'))";
        }

        string order = request.SortBy switch
        {
            "name" => "d.Name",
            "startsAtUtc" => "d.StartsAtUtc",
            "endsAtUtc" => "d.EndsAtUtc",
            _ => "d.CreatedAtUtc"
        };
        string direction = request.SortDirection == "asc" ? "ASC" : "DESC";
#pragma warning disable S2077
        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            $"SELECT COUNT(*) {filterSql};",
            filter,
            cancellationToken: cancellationToken));
#pragma warning restore S2077

        const string dataSql =
            """
            SELECT
                d.Id,
                d.Name,
                d.Code,
                d.Category,
                d.ValueKind,
                d.Value,
                d.IsActive,
                d.IsExclusive,
                d.StartsAtUtc,
                d.EndsAtUtc,
                d.RowVersion, st.PlanStatus
            """;

#pragma warning disable S2077
        List<GetAdminDiscountsDataRow> rows = (await connection.QueryAsync<GetAdminDiscountsDataRow>(new CommandDefinition(
            $"""
            {dataSql}
            {filterSql}
            ORDER BY {order} {direction}, d.Id
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """,
            filter,
            cancellationToken: cancellationToken))).AsList();
#pragma warning restore S2077

        var items = rows.Select(DiscountAdminMapping.ToResponse).ToList();
        if (volume && rows.Count > 0)
        {
            DiscountScope[] scopes = await AdminDiscountScopes.LoadAsync(connection, rows.Select(x => x.Id), cancellationToken);
            Dictionary<Guid, DiscountScope> byId = scopes.ToDictionary(x => x.Id);
            IReadOnlyList<VendorLookupDto> vendors = await pricing.GetVendorsAsync(scopes.SelectMany(x => x.Vendors).Distinct().ToArray(), cancellationToken);
            var names = vendors.ToDictionary(x => x.Id, x => x.Name);
            // Never reuse the exact-code match count as the audience size.
            IReadOnlyDictionary<Guid, int> counts = await directory.CountAsync(scopes.Where(x => !x.IsPublic).ToArray(), null, cancellationToken);
            items = items.Select((item, index) =>
            {
                DiscountScope scope = byId[item.Id];
                return item with
                {
                    VendorName = scope.Vendors.Length == 0 ? null :
                        string.Join("، ", scope.Vendors.Select(id => names.GetValueOrDefault(id) ?? "—")),
                    IsPublic = scope.IsPublic,
                    CustomerCount = scope.IsPublic ? null : counts.GetValueOrDefault(item.Id),
                    PlanStatus = rows[index].PlanStatus
                };
            }).ToList();
        }
        return new PaginatedResult<GetAdminDiscountsResponse>(items, page, pageSize, totalCount);
    }
}
