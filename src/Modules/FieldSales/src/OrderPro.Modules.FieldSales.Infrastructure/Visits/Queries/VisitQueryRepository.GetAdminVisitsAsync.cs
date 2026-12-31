using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.Modules.Customers.PublicApi;
using OrderPro.Modules.Identity.PublicApi;

using OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;
using OrderPro.Modules.FieldSales.Application.Visits;
using OrderPro.Modules.FieldSales.Application.Visits.Queries;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.FieldSales.Application.Visits.Queries.Persistence;

namespace OrderPro.Modules.FieldSales.Infrastructure.Visits.Queries;

internal sealed partial class VisitQueryRepository
{
    public async Task<(int TotalCount, List<AdminRouteVisitResponse> Rows)> GetAdminVisitsAsync(GetAdminVisitsQuery request, int page, int pageSize, string? search, bool hasUserMatch, Guid[] matchedUserIds, bool hasCustomerMatch, Guid[] matchedCustomerIds, bool hasStoreMatch, Guid[] matchedStoreIds, CancellationToken cancellationToken)
    {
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

        int totalCount = await executor.ExecuteScalarAsync<int>(QueryConsistency.Eventual, "fieldsales.GetAdminVisits.ExecuteScalarAsync", $"SELECT COUNT(*) {filters};", filter, cancellationToken);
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

        var rows =
            (await executor.QueryAsync<AdminRouteVisitResponse>(QueryConsistency.Eventual, "fieldsales.GetAdminVisits.QueryAsync", dataSql,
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
                cancellationToken)).ToList();
        return (totalCount, rows);
    }
}
