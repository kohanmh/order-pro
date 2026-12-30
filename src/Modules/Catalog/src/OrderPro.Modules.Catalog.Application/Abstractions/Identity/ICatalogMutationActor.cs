namespace OrderPro.Modules.Catalog.Application.Abstractions.Identity;

// Supplies existing actor evidence; never stores or reserves an idempotency key.
internal interface ICatalogMutationActor
{
    string? GetActor();
}
