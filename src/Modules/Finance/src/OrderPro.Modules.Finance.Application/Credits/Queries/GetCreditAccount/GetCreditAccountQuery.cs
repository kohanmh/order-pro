using OrderPro.BuildingBlocks.Application.Messaging;

namespace OrderPro.Modules.Finance.Application.Credits.Queries.GetCreditAccount;

public sealed record GetCreditAccountQuery(Guid CustomerId, string AccessToken) : IQuery<CreditAccountResponse>;
