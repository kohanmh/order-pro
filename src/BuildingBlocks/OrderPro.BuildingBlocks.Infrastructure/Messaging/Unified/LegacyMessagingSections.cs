namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

public sealed record LegacyMessagingSections(
    LegacyMessagingSectionPolicy Policy, IReadOnlyList<string> Sections, string ErrorMessage);
