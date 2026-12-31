using OrderPro.BuildingBlocks.Domain;

namespace OrderPro.Modules.Identity.PublicApi;

public interface IIdentityPostalInquiryApi
{
    Task<Result<IdentityPostalCodeInquiryResult>> InquirePostalCodeAsync(
        string postalCode,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(Result.Failure<IdentityPostalCodeInquiryResult>(
            Error.Problem("PostalInquiry.NotSupported", "Postal code inquiry is not available in this host.")));

}
