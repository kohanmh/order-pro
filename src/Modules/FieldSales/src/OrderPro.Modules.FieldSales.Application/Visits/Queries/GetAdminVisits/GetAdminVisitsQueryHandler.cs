using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

internal sealed class GetAdminVisitsQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IIdentityApi identity,
    ICustomerDirectoryApi customers)
    : IQueryHandler<GetAdminVisitsQuery, PaginatedResult<AdminRouteVisitResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteVisitResponse>>> Handle(
        GetAdminVisitsQuery request,
        CancellationToken cancellationToken)
    {
        (int page, int pageSize, string term) = PagingNormalizer.Normalize(
            request.Page,
            request.PageSize,
            request.SearchTerm);
        string? search = term.Length == 0 ? null : term;

        Guid[] matchedUserIds = [];
        Guid[] matchedCustomerIds = [];
        Guid[] matchedStoreIds = [];
        if (search is not null)
        {
            Task<IReadOnlyList<Guid>> usersTask = identity.SearchUserIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> customersTask = customers.SearchCustomerIdsAsync(search, cancellationToken);
            Task<IReadOnlyList<Guid>> storesTask = customers.SearchStoreIdsAsync(search, cancellationToken);
            await Task.WhenAll(usersTask, customersTask, storesTask);
            matchedUserIds = [.. (await usersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedCustomerIds = [.. (await customersTask).Where(id => id != Guid.Empty).Distinct()];
            matchedStoreIds = [.. (await storesTask).Where(id => id != Guid.Empty).Distinct()];
        }

        bool hasUserMatch = matchedUserIds.Length > 0;
        bool hasCustomerMatch = matchedCustomerIds.Length > 0;
        bool hasStoreMatch = matchedStoreIds.Length > 0;

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string filters =
            """
            FROM [fieldsales].RouteVisits AS v
            LEFT JOIN [fieldsales].SalesRoutes AS r ON r.Id = v.RouteId
            LEFT JOIN [fieldsales].VisitorProfiles AS p ON p.Id = v.VisitorId
            WHERE (@Day IS NULL OR v.VisitDate = @Day)
              AND (@VisitorId IS NULL OR v.VisitorId = @VisitorId)
              AND (@RouteId IS NULL OR v.RouteId = @RouteId)
              AND (@Status IS NULL OR v.Status = @Status)
              AND (
                    @Search IS NULL
                    OR v.Status LIKE N'%' + @Search + N'%'
                    OR v.Outcome LIKE N'%' + @Search + N'%'
                    OR ISNULL(v.OutcomeNote, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(r.Name, N'') LIKE N'%' + @Search + N'%'
                    OR ISNULL(p.Code, N'') LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.Id) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.RouteId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.VisitorId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.StoreId) LIKE N'%' + @Search + N'%'
                    OR CONVERT(nvarchar(36), v.CustomerId) LIKE N'%' + @Search + N'%'
                    OR (@HasUserMatch = 1 AND p.UserId IN @UserIds)
                    OR (@HasCustomerMatch = 1 AND v.CustomerId IN @CustomerIds)
                    OR (@HasStoreMatch = 1 AND v.StoreId IN @StoreIds)
                  )
            """;

        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        var filter = new
        {
            Day = day,
            request.VisitorId,
            request.RouteId,
            Status = status,
            Search = search,
            HasUserMatch = hasUserMatch ? 1 : 0,
            HasCustomerMatch = hasCustomerMatch ? 1 : 0,
            HasStoreMatch = hasStoreMatch ? 1 : 0,
            UserIds = hasUserMatch ? matchedUserIds : [Guid.Empty],
            CustomerIds = hasCustomerMatch ? matchedCustomerIds : [Guid.Empty],
            StoreIds = hasStoreMatch ? matchedStoreIds : [Guid.Empty]
        };

        int totalCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition($"SELECT COUNT(*) {filters};", filter, cancellationToken: cancellationToken));
        string dataSql =
            $"""
            SELECT
                v.Id, v.RouteId, v.VisitorId, v.StoreId, v.CustomerId, v.VisitDate, v.Sequence, v.Status,
                v.Outcome, v.OutcomeNote, v.AssistedOrderId, v.ClientOperationId, v.StartedAtUtc, v.CompletedAtUtc,
                v.Verification, v.VerificationStrength, v.CheckInLatitude, v.CheckInLongitude,
                v.CheckInDistanceMeters, v.VerificationDetail, v.ScannedNfcTagUid, v.ScannedQrCode,
                v.CreatedAtUtc, v.UpdatedAtUtc
            {filters}
            ORDER BY v.VisitDate DESC, v.Sequence, v.Id
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        List<AdminRouteVisitResponse> rows =
            (await connection.QueryAsync<AdminRouteVisitResponse>(new CommandDefinition(
                dataSql,
                new
                {
                    filter.Day,
                    filter.VisitorId,
                    filter.RouteId,
                    filter.Status,
                    filter.Search,
                    filter.HasUserMatch,
                    filter.HasCustomerMatch,
                    filter.HasStoreMatch,
                    filter.UserIds,
                    filter.CustomerIds,
                    filter.StoreIds,
                    Offset = (page - 1) * pageSize,
                    PageSize = pageSize
                },
                cancellationToken: cancellationToken))).AsList();
        return new PaginatedResult<AdminRouteVisitResponse>(rows, page, pageSize, totalCount);
    }
}
