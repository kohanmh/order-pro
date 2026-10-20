using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Update;

internal sealed class UpdateModelCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateModelCommand>
{
    public async Task<Result> Handle(UpdateModelCommand request, CancellationToken cancellationToken)
    {
        ModelRegistry? model = await store.GetModelAsync(request.Id, cancellationToken);
        if (model is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        string name = (request.Name ?? string.Empty).Trim();
        string version = (request.Version ?? string.Empty).Trim();
        ModelRegistry? duplicate = await store.GetModelByNameVersionAsync(name, version, cancellationToken);
        if (duplicate is not null && duplicate.Id != request.Id)
        {
            return Result.Failure(MarketingIntelErrors.Conflict);
        }

        Result updated = model.Update(
            name,
            version,
            request.MetricsJson,
            request.FeatureSchemaJson,
            request.OwnerId,
            request.Notes);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
