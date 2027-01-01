using Microsoft.Extensions.Configuration;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

/// <summary>Shared binding and cutover checks for the existing module messaging profiles.</summary>
public static class ModuleMessagingConfiguration
{
    // These are the existing operational defaults for Catalog, Finance, Inventory and Pricing.
    // Always return a fresh instance: binding must not mutate a shared default object.
    public static ModuleMessagingOptions StandardDeliveryDefaults() =>
        new() { Delivery = new() { BatchSize = 50, PollMilliseconds = 5_000 } };

    public static ModuleMessagingOptions Read(IConfiguration configuration, string module,
        ModuleMessagingOptions? defaults = null, string? retiredModeError = null,
        LegacyMessagingSections? legacy = null)
    {
        IConfigurationSection messaging = configuration.GetSection($"{module}:Messaging");
        if (legacy is { Policy: LegacyMessagingSectionPolicy.RejectBeforeModeCheck })
        {
            RejectLegacySections(configuration, module, legacy);
        }

        // Some existing profiles do not check retired mode switches. Do not silently tighten them.
        if (retiredModeError is not null && HasRetiredMode(messaging))
        {
            throw new InvalidOperationException(retiredModeError);
        }

        if (legacy is { Policy: LegacyMessagingSectionPolicy.RejectAfterModeCheck })
        {
            RejectLegacySections(configuration, module, legacy);
        }

        IConfigurationSection unified = messaging.GetSection("Unified");
        if (legacy is { Policy: LegacyMessagingSectionPolicy.RequireUnifiedReplacement })
        {
            foreach (string section in legacy.Sections)
            {
                IConfigurationSection old = configuration.GetSection($"{module}:{section}");
                if ((old["BatchSize"] is not null && unified["Delivery:BatchSize"] is null)
                    || (old["IntervalInSeconds"] is not null && unified["Delivery:PollMilliseconds"] is null))
                {
                    throw new InvalidOperationException(legacy.ErrorMessage);
                }
            }
        }

        // Preserve both original binding paths. Customers uses Get<T>(); other profiles bind
        // into their explicitly prepared defaults. Validation stays at messaging registration.
        if (defaults is null)
        {
            return unified.Get<ModuleMessagingOptions>() ?? new();
        }

        unified.Bind(defaults);
        return defaults;
    }

    public static ModuleMessagingOptions ReadWithLegacyInboxDefaults(IConfiguration configuration, string module)
    {
        // Notification still accepts Inbox values as defaults, and Unified explicitly overrides them.
        int poll = configuration.GetValue($"{module}:Inbox:IntervalInSeconds", 5) * 1000;
        int batch = configuration.GetValue($"{module}:Inbox:BatchSize", 50);
        return Read(configuration, module, new ModuleMessagingOptions
        {
            Delivery = new() { BatchSize = batch, PollMilliseconds = poll }
        });
    }

    private static bool HasRetiredMode(IConfigurationSection messaging) =>
        messaging.GetValue<bool>("UseConsumerOutbox") || messaging.GetValue<bool>("TransactionalOutbox:Enabled")
        || !messaging.GetValue("Unified:Enabled", true) || messaging.GetValue<bool>("Unified:ReadLegacyReceipts");

    private static void RejectLegacySections(IConfiguration configuration, string module, LegacyMessagingSections legacy)
    {
        if (legacy.Sections.Any(section => configuration.GetSection($"{module}:{section}").Exists()))
        {
            throw new InvalidOperationException(legacy.ErrorMessage);
        }
    }
}
