using OrderPro.Modules.MarketingIntel.Application.Models.Queries;
using OrderPro.Modules.MarketingIntel.Application.Models.ReadModels;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Identity;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Queries.GetModel;

internal sealed class GetModelQueryHandler(
    IModelsQueryRepository queries,
    IUserDirectoryClient users) : IQueryHandler<GetModelQuery, ModelResponse>
{
    public async Task<Result<ModelResponse>> Handle(GetModelQuery request, CancellationToken cancellationToken)
    {
        GetModelRow? row = await queries.GetModelAsync(request.Id, cancellationToken);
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
}
