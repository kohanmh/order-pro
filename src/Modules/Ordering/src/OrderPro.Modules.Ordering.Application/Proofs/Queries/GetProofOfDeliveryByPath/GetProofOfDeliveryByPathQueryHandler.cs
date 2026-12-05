using OrderPro.Modules.Ordering.Domain.ProofOfDeliveryDeletionJobs;
using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Ordering.Application.Abstractions.Proofs;
using OrderPro.Modules.Ordering.Application.Proofs;

namespace OrderPro.Modules.Ordering.Application.Proofs.Queries.GetProofOfDeliveryByPath;

internal sealed class GetProofOfDeliveryByPathQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IProofObjectStore? store = null)
    : IQueryHandler<GetProofOfDeliveryByPathQuery, ProofDownload>
{
    public async Task<Result<ProofDownload>> Handle(
        GetProofOfDeliveryByPathQuery request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (store is null || request.UserId == Guid.Empty)
        {
            return Result.Failure<ProofDownload>(
                store is null ? ProofErrors.StoreUnavailable : ProofErrors.NotFound);
        }

        string normalized = (request.ProofPath ?? string.Empty).TrimStart('/');
        ProofKind kind;
        if (normalized.StartsWith("signatures/", StringComparison.Ordinal))
        {
            kind = ProofKind.Signature;
        }
        else if (normalized.StartsWith("photos/", StringComparison.Ordinal))
        {
            kind = ProofKind.Photo;
        }
        else
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        Result<string> key = ProofOfDeliveryDeletionJob.ValidateName("proof_of_delivery/" + normalized, kind);
        if (key.IsFailure)
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        string sql =
        """
            SELECT TOP (1)
                r.DriverId,
                o.UserId AS OwnerId
            FROM [ordering].RouteStops AS s
            INNER JOIN [ordering].DeliveryRoutes AS r ON r.Id = s.RouteId
            INNER JOIN [ordering].Orders AS o ON o.Id = s.OrderId
            WHERE (@Kind = 'Signature' AND s.ProofSignatureObjectKey = @Key)
               OR (@Kind = 'Photo' AND s.ProofPhotoObjectKey = @Key)
        """;
        ProofPathAccessRow? row = await connection.QuerySingleOrDefaultAsync<ProofPathAccessRow>(
            new CommandDefinition(sql, new { Kind = kind.ToString(), Key = key.Value }, cancellationToken: cancellationToken));
        if (row is null || !ProofAccessPolicy.CanRead(request.UserId, request.IsAdmin, row.DriverId, row.OwnerId))
        {
            return Result.Failure<ProofDownload>(ProofErrors.NotFound);
        }

        return await ProofDownloadOpener.OpenAsync(store, key.Value, kind, cancellationToken);
    }

    private sealed record ProofPathAccessRow(Guid DriverId, Guid OwnerId);
}
