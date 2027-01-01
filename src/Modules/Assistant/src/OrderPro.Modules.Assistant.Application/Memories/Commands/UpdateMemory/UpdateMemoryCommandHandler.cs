using OrderPro.Modules.Assistant.Application.Abstractions.Data;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.UpdateMemory;

internal sealed class UpdateMemoryCommandHandler(ICustomerMemoryCommandRepository customerMemoryRepository, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<UpdateMemoryCommand>
{
    public async Task<Result> Handle(UpdateMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await customerMemoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (memory is null || !memory.MatchesScope(request.CustomerId, request.StoreId))
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result changed = memory.Update(request.Content, clock.UtcNow);
        if (changed.IsFailure)
        {
            return changed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
