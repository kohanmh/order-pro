using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.AdminRejectMemory;

internal sealed class AdminRejectMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdminRejectMemoryCommand>
{
    public async Task<Result> Handle(AdminRejectMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result rejected = memory.Reject(request.ActorUserId, clock.UtcNow);
        if (rejected.IsFailure)
        {
            return rejected;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
