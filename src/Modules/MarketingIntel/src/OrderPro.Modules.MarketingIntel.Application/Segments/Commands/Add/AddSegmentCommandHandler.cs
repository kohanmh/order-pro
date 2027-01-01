using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Add;

internal sealed class AddSegmentCommandHandler(
    ISegmentDefinitionCommandRepository segmentDefinitionCommands,
    IUnitOfWork unitOfWork,
    IDateTimeProvider clock) : ICommandHandler<AddSegmentCommand, Guid>
{
    public async Task<Result<Guid>> Handle(AddSegmentCommand request, CancellationToken cancellationToken)
    {
        Result<SegmentDefinition> created = SegmentDefinition.Create(
            request.Name,
            request.RuleJson,
            clock.UtcNow,
            request.OwnerId,
            request.Version,
            request.Description);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        segmentDefinitionCommands.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
