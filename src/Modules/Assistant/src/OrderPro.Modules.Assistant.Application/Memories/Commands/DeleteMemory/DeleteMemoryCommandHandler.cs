using OrderPro.Modules.Assistant.Application.Abstractions.Data;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.DeleteMemory;

internal sealed class DeleteMemoryCommandHandler(ICustomerMemoryCommandRepository customerMemoryRepository, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteMemoryCommand>
{
    public async Task<Result> Handle(DeleteMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await customerMemoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (memory is null || !memory.MatchesScope(request.CustomerId, request.StoreId))
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        customerMemoryRepository.Delete(memory);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
