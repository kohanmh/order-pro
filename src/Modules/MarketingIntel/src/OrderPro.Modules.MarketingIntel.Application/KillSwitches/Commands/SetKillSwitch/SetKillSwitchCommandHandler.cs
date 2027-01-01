using OrderPro.Modules.MarketingIntel.Domain.KillSwitches;
using OrderPro.BuildingBlocks.Application.Clock;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.MarketingIntel.Application.Abstractions.Data;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Commands.SetKillSwitch;

internal sealed class SetKillSwitchCommandHandler(IKillSwitchCommandRepository killSwitchCommands, IUnitOfWork unitOfWork, IDateTimeProvider clock)
    : ICommandHandler<SetKillSwitchCommand>
{
    public async Task<Result> Handle(SetKillSwitchCommand request, CancellationToken cancellationToken)
    {
        DateTime now = clock.UtcNow;
        KillSwitch? existing = await killSwitchCommands.GetKillSwitchAsync(request.Scope, cancellationToken);
        if (existing is null)
        {
            killSwitchCommands.Add(KillSwitch.Create(request.Scope, request.Blocked, now));
        }
        else
        {
            existing.Set(request.Blocked, now);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
