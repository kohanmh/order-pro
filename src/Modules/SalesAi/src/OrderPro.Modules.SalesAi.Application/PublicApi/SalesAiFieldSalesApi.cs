using OrderPro.BuildingBlocks.Application.Composition;
using MediatR;
using System.Text.Json;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.SalesAi.Application.Abstractions.Customers;
using OrderPro.Modules.SalesAi.Application.Abstractions.Identity;
using OrderPro.Modules.SalesAi.Application.Briefings.Queries.GetBriefings;
using OrderPro.Modules.SalesAi.Application.Opportunities.Commands.OpenSalesOpportunity;
using OrderPro.Modules.SalesAi.Application.Opportunities.Queries.ListOpportunities;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ProposeOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.ApplyOfferToCart;
using OrderPro.Modules.SalesAi.Application.Offers.Commands.RejectCustomerOffer;
using OrderPro.Modules.SalesAi.Application.Offers.Queries.ListOffers;
using OrderPro.Modules.SalesAi.Application.Policies.Queries.ListPolicies;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.CompleteVisit;
using OrderPro.Modules.SalesAi.Application.Visits.Commands.PrepareVisitDraft;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.GetVisit;
using OrderPro.Modules.SalesAi.Application.Visits.Queries.ListVisits;
using OrderPro.Modules.SalesAi.PublicApi.FieldSales;

namespace OrderPro.Modules.SalesAi.Application.PublicApi;

[ModulePublicApi(typeof(ISalesAiFieldSalesApi))]
public sealed class SalesAiFieldSalesApi(ISender sender, ISalesAiCaller caller, ICustomerDirectoryClient customers) : ISalesAiFieldSalesApi
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<Result<string>> ListOpportunitiesAsync(Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        ReadAsync(_ => new ListOpportunitiesQuery(customerId, storeId), customerId, storeId, cancellationToken);

    public Task<Result<string>> CreateOpportunityAsync(SalesAiOpportunityRequest request, CancellationToken cancellationToken) =>
        ReadAsync(actor => new OpenSalesOpportunityCommand(request.CustomerId, request.ProductId, request.Title, request.Score,
            request.StoreId, actor, request.Reason, request.Source, request.OpportunityType, request.MetadataJson),
            request.CustomerId, request.StoreId, cancellationToken, id => new { id });

    public Task<Result<string>> ListOffersAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken) =>
        ReadAsync(actor => new ListOffersQuery(page, pageSize, customerId, storeId, actor), customerId, storeId, cancellationToken);

    public Task<Result<string>> CreateOfferAsync(SalesAiOfferRequest request, CancellationToken cancellationToken) =>
        ReadAsync(actor => new ProposeOfferCommand(request.CustomerId, request.ProductId, request.Amount,
            StoreId: request.StoreId, UserId: actor, SuggestedQuantity: request.SuggestedQuantity, Pitch: request.Pitch, Reason: request.Reason),
            request.CustomerId, request.StoreId, cancellationToken, id => new { id });

    public Task<Result<string>> ApplyOfferAsync(Guid id, Guid customerId, Guid storeId, string? idempotencyKey, CancellationToken cancellationToken) =>
        MutateAsync(actor => new ApplyOfferToCartCommand(id, storeId, idempotencyKey, customerId, actor), customerId, storeId, cancellationToken);

    public Task<Result<string>> RejectOfferAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        MutateAsync(actor => new RejectCustomerOfferCommand(id, customerId, storeId, actor), customerId, storeId, cancellationToken);

    public Task<Result<string>> ListPoliciesAsync(CancellationToken cancellationToken) =>
        ReadAsync(_ => new ListPoliciesQuery(ActiveOnly: true), null, null, cancellationToken);

    public Task<Result<string>> GetVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        ReadAsync(actor => new GetVisitQuery(id, actor, customerId, storeId), customerId, storeId, cancellationToken);

    public Task<Result<string>> CompleteVisitAsync(Guid id, Guid customerId, Guid storeId, CancellationToken cancellationToken) =>
        MutateAsync(actor => new CompleteVisitCommand(id, actor, customerId, storeId), customerId, storeId, cancellationToken);

    public Task<Result<string>> PrepareVisitDraftAsync(Guid id, Guid customerId, Guid storeId, Guid? briefingId, CancellationToken cancellationToken) =>
        MutateAsync(actor => new PrepareVisitDraftCommand(id, briefingId, actor, customerId, storeId), customerId, storeId, cancellationToken);

    public Task<Result<string>> ListBriefingsAsync(int page, int pageSize, DateOnly? day, CancellationToken cancellationToken) =>
        ReadAsync(actor => new GetBriefingsQuery(page, pageSize, actor, day ?? DateOnly.FromDateTime(DateTime.UtcNow)), null, null, cancellationToken);

    public Task<Result<string>> ListVisitsAsync(Guid customerId, Guid storeId, int page, int pageSize, CancellationToken cancellationToken) =>
        ReadAsync(actor => new ListVisitsQuery(page, pageSize, actor, customerId, storeId), customerId, storeId, cancellationToken);

    private async Task<Result<Guid>> AuthorizeAsync(Guid? customerId, Guid? storeId, CancellationToken cancellationToken)
    {
        Guid? actor = await caller.GetAuthorizedVisitorAsync(cancellationToken);
        if (actor is not Guid user)
        {
            return Result.Failure<Guid>(Error.Forbidden("SalesAi.VisitorForbidden", "Visitor permission is required."));
        }
        if (customerId is Guid customer && storeId is Guid store &&
            !await customers.CanAccessStoreAsync(customer, store, cancellationToken))
        {
            return Result.Failure<Guid>(Error.Forbidden("SalesAi.StoreForbidden", "Store access is required."));
        }
        return user;
    }

    private async Task<Result<string>> ReadAsync<T>(Func<Guid, IRequest<Result<T>>> request, Guid? customerId, Guid? storeId,
        CancellationToken cancellationToken, Func<T, object>? transform = null)
    {
        Result<Guid> auth = await AuthorizeAsync(customerId, storeId, cancellationToken);
        if (auth.IsFailure) { return Result.Failure<string>(auth.Error); }
        Result<T> result = await sender.Send(request(auth.Value), cancellationToken);
        if (result.IsFailure) { return Result.Failure<string>(result.Error); }
        return JsonSerializer.Serialize(transform is null ? result.Value : transform(result.Value), Json);
    }

    private async Task<Result<string>> MutateAsync(Func<Guid, IRequest<Result>> request, Guid customerId, Guid storeId,
        CancellationToken cancellationToken)
    {
        Result<Guid> auth = await AuthorizeAsync(customerId, storeId, cancellationToken);
        if (auth.IsFailure) { return Result.Failure<string>(auth.Error); }
        Result result = await sender.Send(request(auth.Value), cancellationToken);
        return result.IsFailure ? Result.Failure<string>(result.Error) : string.Empty;
    }
}