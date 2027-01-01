using OrderPro.Modules.Assistant.Application.Abstractions.Data;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.AdminConfirmMemory;

internal sealed class AdminConfirmMemoryCommandHandler(ICustomerMemoryCommandRepository customerMemoryRepository, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<AdminConfirmMemoryCommand>
{
    public async Task<Result> Handle(AdminConfirmMemoryCommand request, CancellationToken cancellationToken)
    {
        CustomerMemory? memory = await customerMemoryRepository.GetByIdAsync(request.Id, cancellationToken);
        if (memory is null)
        {
            return Result.Failure(AssistantErrors.NotFound);
        }

        Result confirmed = memory.Confirm(request.ActorUserId, clock.UtcNow);
        if (confirmed.IsFailure)
        {
            return confirmed;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
