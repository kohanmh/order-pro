namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

/// <summary>Compatibility with a module's existing legacy delivery configuration.</summary>
public enum LegacyMessagingSectionPolicy
{
    RejectBeforeModeCheck,
    RejectAfterModeCheck,
    RequireUnifiedReplacement
}
