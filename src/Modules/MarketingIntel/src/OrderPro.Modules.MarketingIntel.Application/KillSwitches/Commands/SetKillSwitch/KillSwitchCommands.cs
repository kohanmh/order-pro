using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.Modules.MarketingIntel.Domain;

namespace OrderPro.Modules.MarketingIntel.Application.KillSwitches.Commands.SetKillSwitch;

public sealed record SetKillSwitchCommand(KillScope Scope, bool Blocked) : ICommand;
