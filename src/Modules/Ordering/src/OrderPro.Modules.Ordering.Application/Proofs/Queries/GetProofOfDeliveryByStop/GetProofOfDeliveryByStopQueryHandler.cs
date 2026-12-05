using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByStop;

internal sealed class GetProofOfDeliveryByStopQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IProofObjectStore? store = null)
    : IQueryHandler<GetProofOfDeliveryByStopQuery, ProofDownload>
{
    public async Task<Result<ProofDownload>> Handle(
        GetProofOfDeliveryByStopQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (store is null)
        {
            return Result.Failure<ProofDownload>(ProofErrors.StoreUnavailable);
        }

        if (request.UserId == Guid.Empty || !ProofKindParser.TryParse(request.Kind, out ProofKind kind))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
        """
            SELECT
                s.[ProofSignatureObjectKey],
                s.[ProofPhotoObjectKey],
                r.[DriverId],
                o.[UserId] AS OwnerId
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE s.[Id] = @StopId
        """;
        ProofStopAccessRow? row = await connection.QuerySingleOrDefaultAsync<ProofStopAccessRow>(
            new CommandDefinition(sql, new { request.StopId }, cancellationToken: cancellationToken));
        if (row is null || !ProofAccessPolicy.CanRead(request.UserId, request.IsAdmin, row.DriverId, row.OwnerId))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        string? key = kind == ProofKind.Signature ? row.ProofSignatureObjectKey : row.ProofPhotoObjectKey;
        return await ProofDownloadOpener.OpenAsync(store, key, kind, cancellationToken);
    }

    private sealed record ProofStopAccessRow(
        string? ProofSignatureObjectKey,
        string? ProofPhotoObjectKey,
        Guid DriverId,
        Guid OwnerId);
}
