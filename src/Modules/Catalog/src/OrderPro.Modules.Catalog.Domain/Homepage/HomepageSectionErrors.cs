using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Catalog.Domain.Homepage;

public static class HomepageSectionErrors
{
    public static Error NotFound(Guid sectionId) =>
        Error.NotFound("HomepageSections.NotFound", $"The homepage section with the identifier {sectionId} was not found");

    public static readonly Error InvalidMaxProducts =
        Error.Problem("HomepageSections.InvalidMaxProducts", "Max products must be at least 1");

    public static readonly Error ReversedSchedule =
        Error.Problem("HomepageSections.ReversedSchedule", "Homepage section end cannot precede its start");

    public static readonly Error ConcurrencyConflict =
        Error.Conflict("HomepageSections.ConcurrencyConflict", "Homepage section changed since it was loaded");

    public static readonly Error InvalidRowVersion =
        Error.Problem("HomepageSections.InvalidRowVersion", "Invalid row version");

    public static readonly Error InvalidDisplayType =
        Error.Problem("HomepageSections.InvalidDisplayType", "Invalid homepage display type");

    public static readonly Error AudienceUnavailable =
        Error.Problem("Homepage.AudienceUnavailable", "Homepage audience could not be resolved");

    public static readonly Error StoreUnavailable =
        Error.Problem("Homepage.StoreUnavailable", "Homepage store could not be resolved");

    public static readonly Error StockUnavailable =
        Error.Problem("Homepage.StockUnavailable", "Homepage stock could not be resolved");
}
