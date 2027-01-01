using OrderPro.Modules.Assistant.Application.Abstractions.Data;

namespace OrderPro.Modules.Assistant.Application.Memories.Commands.ProposeMemory;

internal sealed class ProposeMemoryCommandHandler(ICustomerMemoryCommandRepository customerMemoryRepository, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<ProposeMemoryCommand, Guid>
{
    public async Task<Result<Guid>> Handle(ProposeMemoryCommand request, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse(request.Category.Replace("_", string.Empty), ignoreCase: true, out MemoryCategory category))
        {
            return Result.Failure<Guid>(AssistantErrors.Invalid);
        }

        Result<CustomerMemory> created = CustomerMemory.Propose(
            request.UserId,
            request.CustomerId,
            request.StoreId,
            category,
            request.Content,
            clock.UtcNow);
        if (created.IsFailure)
        {
            return Result.Failure<Guid>(created.Error);
        }

        customerMemoryRepository.Add(created.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return created.Value.Id;
    }
}
