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

    // Only the oldest row from each lane competes. An optional fresh head start is finite:
    // arrivals after that window cannot overtake an already due delivery.
    internal static string FairClaim(string table, string eligibility) => $"""
        ;WITH fresh AS (
            SELECT TOP(1) Id, OccurredOnUtc FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
            WHERE {eligibility} AND NextAttemptAtUtc IS NULL
            ORDER BY OccurredOnUtc, Id
        ), scheduled AS (
            SELECT TOP(1) Id, OccurredOnUtc, NextAttemptAtUtc
            FROM {table} WITH (UPDLOCK, READPAST, READCOMMITTEDLOCK)
            WHERE {eligibility} AND NextAttemptAtUtc <= SYSUTCDATETIME()
            ORDER BY NextAttemptAtUtc, OccurredOnUtc, Id
        ), next_message AS (
            SELECT TOP(1) Id FROM (
                SELECT Id, OccurredOnUtc, DATEADD(second, -@FreshHeadStartSeconds, OccurredOnUtc) AS ReadyAt FROM fresh
                UNION ALL
                SELECT Id, OccurredOnUtc, NextAttemptAtUtc FROM scheduled
            ) candidates
            ORDER BY ReadyAt, OccurredOnUtc, Id
        )
        """;
}
