using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;

internal sealed class GetModelQueryHandler(
    IDbConnectionFactory dbConnectionFactory,
    IUserDirectoryClient users) : IQueryHandler<GetModelQuery, ModelResponse>
{
    public async Task<Result<ModelResponse>> Handle(GetModelQuery request, CancellationToken cancellationToken)
    {
        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);
        const string sql =
            """
            SELECT
                m.Id,
                m.Name,
                m.Version,
                m.Status,
                m.MetricsJson,
                m.FeatureSchemaJson,
                m.OwnerId,
                m.Notes,
                m.CreatedAtUtc
            FROM [marketingintel].[ModelRegistries] AS m
            WHERE m.Id = @Id;
            """;

        ModelRow? row = await connection.QuerySingleOrDefaultAsync<ModelRow>(
            new CommandDefinition(sql, new { request.Id }, cancellationToken: cancellationToken));
        if (row is null)
        {
            return Result.Failure<ModelResponse>(MarketingIntelErrors.NotFound);
        }

        IReadOnlyDictionary<Guid, string> ownerNames = await users.GetUserNamesAsync(
            row.OwnerId is Guid ownerId && ownerId != Guid.Empty ? [ownerId] : [],
            cancellationToken);

        return new ModelResponse(
            row.Id,
            row.Name,
            row.Version,
            row.Status,
            row.MetricsJson,
            row.FeatureSchemaJson,
            NamedOrNull(row.OwnerId, ownerNames),
            row.Notes,
            row.CreatedAtUtc);
    }

    private static ModelNamedRef Named(Guid id, IReadOnlyDictionary<Guid, string> names) =>
        new(id, names.TryGetValue(id, out string? name) ? name : string.Empty);

    private static ModelNamedRef? NamedOrNull(Guid? id, IReadOnlyDictionary<Guid, string> names) =>
        id is Guid value && value != Guid.Empty ? Named(value, names) : null;

    private sealed record ModelRow(
        Guid Id,
        string Name,
        string Version,
        string Status,
        string MetricsJson,
        string FeatureSchemaJson,
        Guid? OwnerId,
        string Notes,
        DateTime CreatedAtUtc);
}
