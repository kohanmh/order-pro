namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetMobileCredit;

public sealed record GetMobileCreditQuery(Guid CustomerId, Guid UserId) : IQuery<CreditAccountResponse>;
