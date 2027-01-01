using OrderPro.Modules.MarketingIntel.Domain.Segments;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Segments.Commands.Delete;

internal sealed class DeleteSegmentCommandHandler(ISegmentDefinitionCommandRepository segmentDefinitionCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteSegmentCommand>
{
    public async Task<Result> Handle(DeleteSegmentCommand request, CancellationToken cancellationToken)
    {
        SegmentDefinition? segment = await segmentDefinitionCommands.GetByIdAsync(request.Id, cancellationToken);
        if (segment is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        await segmentDefinitionCommands.DeleteWithMembershipsAsync(segment, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
