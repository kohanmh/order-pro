using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Commands;

public sealed record SetKillSwitchCommand(KillScope Scope, bool Blocked) : ICommand;

internal sealed class SetKillSwitchCommandHandler(IMarketingIntelRepository store, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<SetKillSwitchCommand>
{
    public async Task<Result> Handle(SetKillSwitchCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        KillSwitch? existing = await store.GetKillSwitchAsync(request.Scope, cancellationToken);
        if (existing is null)
        {
            store.AddKillSwitch(KillSwitch.Create(request.Scope, request.Blocked, now));
        }
        else
        {
            existing.Set(request.Blocked, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
