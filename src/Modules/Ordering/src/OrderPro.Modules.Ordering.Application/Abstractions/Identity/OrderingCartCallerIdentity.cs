namespace OrderPro.Modules.Ordering.Application.Abstractions.Identity;

internal sealed record OrderingCartCallerIdentity(Guid ActorUserId, Guid PricingUserId, bool IsVisitorSession, string BearerToken);