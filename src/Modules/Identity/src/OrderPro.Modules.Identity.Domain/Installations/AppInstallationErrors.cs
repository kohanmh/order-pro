using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Domain.Installations;

public static class AppInstallationErrors
{
    public static readonly Error NotFound =
        Error.NotFound("AppInstallations.NotFound", "The app installation was not found.");
}
