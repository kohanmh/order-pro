using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Edit;

internal sealed class EditSegmentCommandHandler(
    ISegmentDefinitionCommandRepository segmentDefinitionCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<EditSegmentCommand>
{
    public async Task<Result> Handle(EditSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await segmentDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (segment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        Result updated = segment.Update(
            request.Name,
            request.RuleJson,
            clock.UtcNow,
            request.OwnerId,
            request.Version,
            request.Description,
            request.IsActive);
        if (updated.IsFailure)
        {
            return updated;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
