using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Application.Pagination;
using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.FieldSales.Application.Visits.Queries.GetAdminVisits;

internal sealed class GetAdminVisitsQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<GetAdminVisitsQuery, PaginatedResult<AdminRouteVisitResponse>>
{
    public async Task<Result<PaginatedResult<AdminRouteVisitResponse>>> Handle(
        GetAdminVisitsQuery request,
        CancellationToken cancellationToken)
    {
        int page = request.Page < 1 ? 1 : request.Page;
        int pageSize = request.PageSize switch
        {
            < 1 => 1,
            > 100 => 100,
            _ => request.PageSize
        };

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync();
        const string filters =
            """
            FROM [fieldsales].RouteVisits AS v
            WHERE (@Day IS NULL OR v.VisitDate = @Day)
              AND (@VisitorId IS NULL OR v.VisitorId = @VisitorId)
              AND (@RouteId IS NULL OR v.RouteId = @RouteId)
              AND (@Status IS NULL OR v.Status = @Status)
            """;

        string? status = string.IsNullOrWhiteSpace(request.Status) ? null : request.Status;
        var day = request.Day?.ToDateTime(TimeOnly.MinValue);
        var parameters = new
        {
            Day = day,
            request.VisitorId,
            request.RouteId,
            Status = status,
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        int totalCount = await connection.ExecuteScalarAsync<int>($"SELECT COUNT(*) {filters};", parameters);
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
            (await connection.QueryAsync<AdminRouteVisitResponse>(dataSql, parameters)).AsList();
        return new PaginatedResult<AdminRouteVisitResponse>(rows, page, pageSize, totalCount);
    }
}
