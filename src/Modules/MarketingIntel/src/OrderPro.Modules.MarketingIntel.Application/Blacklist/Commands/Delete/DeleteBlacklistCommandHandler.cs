using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Delete;

internal sealed class DeleteBlacklistCommandHandler(IBlacklistEntryCommandRepository blacklistEntryCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteBlacklistCommand>
{
    public async Task<Result> Handle(DeleteBlacklistCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await blacklistEntryCommands.GetByIdAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        blacklistEntryCommands.Delete(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
