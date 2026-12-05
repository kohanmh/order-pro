using System.Data.Common;
using Dapper;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Application.Messaging;
using OrderPro.BuildingBlocks.Domain;
using OrderPro.Modules.Customers.Application.Abstractions.Idempotency;

namespace OrderPro.Modules.Customers.Application.Customers.Queries.ValidateCampaignCategories;

internal sealed class ValidateCampaignCategoriesQueryHandler(IDbConnectionFactory dbConnectionFactory)
    : IQueryHandler<ValidateCampaignCategoriesQuery, CampaignCategoryValidationResponse>
{
    public async Task<Result<CampaignCategoryValidationResponse>> Handle(
        ValidateCampaignCategoriesQuery request,
        CancellationToken cancellationToken)
    {
        Guid[] customerIds = IdentifierNormalizer.Normalize(request.CustomerCategoryIds);
        Guid[] storeIds = IdentifierNormalizer.Normalize(request.StoreCategoryIds);

        await using DbConnection connection = await dbConnectionFactory.OpenConnectionAsync(cancellationToken);

        Guid[] activeCustomers = customerIds.Length == 0
            ? []
            : (await connection.QueryAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM [customers].CustomerCategories WHERE IsActive = 1 AND Id IN @Ids;",
                new { Ids = customerIds }, cancellationToken: cancellationToken))).ToArray();

        Guid[] existingStores = storeIds.Length == 0
            ? []
            : (await connection.QueryAsync<Guid>(new CommandDefinition(
                "SELECT Id FROM [customers].StoreCategories WHERE Id IN @Ids;",
                new { Ids = storeIds }, cancellationToken: cancellationToken))).ToArray();

        Guid[] invalidCustomers = customerIds.Except(activeCustomers).ToArray();
        Guid[] invalidStores = storeIds.Except(existingStores).ToArray();

        return new CampaignCategoryValidationResponse(
            invalidCustomers.Length == 0 && invalidStores.Length == 0,
            invalidCustomers,
            invalidStores);
    }
}
