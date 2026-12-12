namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;

public sealed record GetCreditAccountQuery(Guid CustomerId, Guid UserId) : IQuery<CreditAccountResponse>;
