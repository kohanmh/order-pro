using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Toggle;

internal sealed class ToggleBlacklistCommandHandler(IBlacklistEntryCommandRepository blacklistEntryCommands, IUnitOfWork unitOfWork)
    : ICommandHandler<ToggleBlacklistCommand>
{
    public async Task<Result> Handle(ToggleBlacklistCommand request, CancellationToken cancellationToken)
    {
        BlacklistEntry? entry = await blacklistEntryCommands.GetByIdAsync(request.Id, cancellationToken);
        if (entry is null)
        {
            return Result.Failure(MarketingIntelErrors.NotFound);
        }

        entry.Toggle();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
