namespace OrderPro.Modules.MarketingIntel.Application.HostReads.Queries.ListHosts.Responses;

public sealed record HostIdentityResponse(
    Guid Id,
    string FirstName,
    string LastName,
    string Mobile,
    string Username,
    string Email,
    string Status);
