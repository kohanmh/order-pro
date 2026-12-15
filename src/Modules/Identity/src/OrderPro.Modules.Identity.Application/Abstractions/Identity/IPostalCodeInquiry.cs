using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface IPostalCodeInquiry
{
    Task<Result<PostalCodeInquiryResult>> InquireAsync(
        string postalCode,
        CancellationToken cancellationToken);
}

public sealed record PostalCodeInquiryResult(
    string PostalCode,
    string? Province,
    string? TownShip,
    string? LocalityName,
    string? LocalityType,
    string? SubLocality,
    string? Street,
    string? Street2,
    string? HouseNumber,
    string? Address,
    string? Latitude,
    string? Longitude,
    string? TrackId);
