using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public sealed record IdentityUserDetails(Guid Id, string FirstName, string LastName, string Mobile, string Username, string Email, string Status);
