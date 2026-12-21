using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace OrderPro.BuildingBlocks.Infrastructure.Messaging.Unified;

internal static class MessagingSql
{
    internal static string Table<TEntity>(DbContext context) where TEntity : class
    {
        IEntityType entity = context.Model.FindEntityType(typeof(TEntity))
            ?? throw new InvalidOperationException("Module messaging has no mapping in the owning DbContext.");
        return context.GetService<ISqlGenerationHelper>().DelimitIdentifier(entity.GetTableName()!, entity.GetSchema());
    }
}
