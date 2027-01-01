using OrderPro.Modules.MarketingIntel.Domain.Blacklist;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.Blacklist.Commands.Create;

internal sealed class CreateBlacklistCommandHandler(IBlacklistEntryCommandRepository blacklistEntryCommands, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<CreateBlacklistCommand, Guid>
{
    public async Task<Result<Guid>> Handle(CreateBlacklistCommand request, CancellationToken cancellationToken)
    {
        if (request.UserId is null && string.IsNullOrWhiteSpace(request.Destination))
        {
            return Result.Failure<Guid>(MarketingIntelErrors.Invalid);
        }

        var entry = BlacklistEntry.Create(request.UserId, request.Destination, request.Reason, clock.UtcNow);
        blacklistEntryCommands.Add(entry);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return entry.Id;
    }
}
