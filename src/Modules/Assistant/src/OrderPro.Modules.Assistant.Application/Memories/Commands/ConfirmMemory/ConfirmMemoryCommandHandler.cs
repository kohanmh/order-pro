using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.ConfirmMemory;

internal sealed class ConfirmMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ConfirmMemoryCommand>
{
    public async Task<Result> Handle(ConfirmMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null || !memory.MatchesScope(request.CustomerId, request.StoreId))
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result changed = memory.Confirm(request.ActorUserId, clock.UtcNow, request.ValueHash);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
