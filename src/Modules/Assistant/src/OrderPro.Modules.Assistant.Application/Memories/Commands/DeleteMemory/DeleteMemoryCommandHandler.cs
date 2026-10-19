using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Assistant.Application.Abstractions.Data;
using OrderPro.Modules.Assistant.Domain;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.DeleteMemory;

internal sealed class DeleteMemoryCommandHandler(IAssistantRepository store, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteMemoryCommand>
{
    public async Task<Result> Handle(DeleteMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await store.GetMemoryAsync(request.Id, cancellationToken);
        if (memory is null || !memory.MatchesScope(request.CustomerId, request.StoreId))
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        store.RemoveMemory(memory);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
