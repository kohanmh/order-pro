using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.Application.Abstractions.Identity;

public interface IIdentityInquiry
{
    Task<Result<IdentityInquiryResult>> InquireAsync(
        string nationalCode,
        string birthDate,
        CancellationToken cancellationToken);
}

public sealed record IdentityInquiryResult(
    string FirstName,
    string LastName,
    string? FatherName,
    string? BirthDate,
    string? NationalId,
    string? Gender,
    string? DeathStatus,
    string? IdentityNo,
    string? IdentitySeri,
    string? IdentitySerial,
    string? OfficeName,
    string? TrackId);
