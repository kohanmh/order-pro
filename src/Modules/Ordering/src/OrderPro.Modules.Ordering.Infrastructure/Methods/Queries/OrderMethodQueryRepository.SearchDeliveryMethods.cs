using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.Modules.Ordering.Application.Methods.Queries.SearchDeliveryMethods;

namespace OrderPro.Modules.Ordering.Infrastructure.Methods.Queries;

internal sealed partial class OrderMethodQueryRepository
{
    public Task<IReadOnlyList<SearchDeliveryMethodsQueryHandler.DeliveryMethodRow>> SearchDeliveryAsync(string? search, bool? active, Guid[]? allowed, string? name, Guid? id, int take, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                m.[Id],
                m.[Name]
            FROM [ordering].DeliveryMethods AS m
            WHERE (@Active IS NULL OR m.IsActive = @Active)
              AND (@Search IS NULL OR m.Name LIKE N'%' + @Search + N'%')
              AND (@Restrict = 0 OR m.Id IN @AllowedIds)
              AND (
                    @Name IS NULL
                    OR m.[Name] > @Name
                    OR (m.[Name] = @Name AND m.[Id] > @Id)
                  )
            ORDER BY m.[Name], m.[Id]
            OFFSET 0 ROWS
            FETCH NEXT @Take ROWS ONLY;
            """;
        return executor.QueryAsync<SearchDeliveryMethodsQueryHandler.DeliveryMethodRow>(QueryConsistency.Strong, "ordering.delivery-method.search", sql,
            new { Search = search, Active = active, Restrict = allowed is null ? 0 : 1, AllowedIds = allowed ?? [Guid.Empty], Name = name, Id = id, Take = take }, cancellationToken);
    }
}
