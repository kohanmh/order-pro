using Microsoft.AspNetCore.Http;

namespace OrderPro.Modules.Finance.Presentation;

internal static class FinanceHttp
{
    public static IResult Created<T>(T value) =>
        Results.Json(value, statusCode: StatusCodes.Status201Created);
}
