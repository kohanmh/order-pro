using System.Data.Common;

namespace OrderPro.BuildingBlocks.Application.Data;

public interface IDbConnectionFactory
{
    ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default);
}