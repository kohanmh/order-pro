using OrderPro.Modules.MarketingIntel.Domain.Models;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Models.Commands.Add;

internal sealed class AddModelCommandHandler(
    IModelRegistryCommandRepository modelRegistryCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock)
    : ICommandHandler<AddModelCommand, Guid>
{
    public async Task<Result<Guid>> Handle(AddModelCommand request, CancellationToken cancellationToken)
    {
        if (await modelRegistryCommands.GetModelByNameVersionAsync(
                (request.Name ?? string.Empty).Trim(),
                (request.Version ?? string.Empty).Trim(),
                cancellationToken) is not null)
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Conflict);
        }

        Result<ModelRegistry> created = ModelRegistry.Register(
            request.Name ?? string.Empty,
            request.Version ?? string.Empty,
            request.MetricsJson,
            request.FeatureSchemaJson,
            request.OwnerId,
            request.Notes,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        modelRegistryCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
