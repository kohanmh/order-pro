using OrderPro.BuildingBlocks.Application.Composition;
using System.Globalization;
using MediatR;
using Microsoft.Extensions.Logging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Identity.Application.Abstractions.Identity;
using OrderPro.Modules.Identity.Application.Settings.Get;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUserProductCategories;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUsersByIds;
using OrderPro.Modules.Identity.Application.Users.Queries.GetUser;
using OrderPro.Modules.Identity.Application.Users.Queries.SearchUserIds;
using OrderPro.Modules.Identity.PublicApi;

namespace OrderPro.Modules.Identity.Application.Users.PublicApi;

[ModulePublicApi(typeof(IIdentityPostalInquiryApi))]
internal sealed class IdentityPostalInquiryApi(IPostalCodeInquiry postalCodeInquiry) : IIdentityPostalInquiryApi
{
    public async Task<Result<IdentityPostalCodeInquiryResult>> InquirePostalCodeAsync(
        string postalCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(postalCode))
        {
            return Result.Failure<IdentityPostalCodeInquiryResult>(PostalCodeInquiryErrors.NotFound);
        }

        Result<PostalCodeInquiryResult> result = await postalCodeInquiry.InquireAsync(postalCode.Trim(), cancellationToken);
        if (result.IsFailure)
        {
            return Result.Failure<IdentityPostalCodeInquiryResult>(result.Error);
        }

        PostalCodeInquiryResult row = result.Value;
        return new IdentityPostalCodeInquiryResult(
            row.PostalCode,
            row.Province,
            row.TownShip,
            row.LocalityName,
            row.LocalityType,
            row.SubLocality,
            row.Street,
            row.Street2,
            row.HouseNumber,
            row.Address,
            row.Latitude,
            row.Longitude,
            row.TrackId);
    }

}
