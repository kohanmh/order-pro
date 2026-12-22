using System.Text;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

public static class ReadOnlySqlValidator
{
    public static void Validate(string sql)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sql);
        var parser = new TSql170Parser(initialQuotedIdentifiers: true);
        using var input = new StringReader(sql);
        IList<TSqlParserToken> tokens = parser.GetTokenStream(input, out IList<ParseError> tokenErrors);
        if (tokenErrors.Count != 0)
        {
            throw InvalidQuery();
        }

        using var normalized = new StringReader(ExpandListSyntax(tokens));
        if (parser.Parse(normalized, out IList<ParseError> errors) is not TSqlScript script
            || errors.Count != 0 || script.Batches.Count != 1
            || script.Batches[0].Statements.Count == 0)
        {
            throw InvalidQuery();
        }

        var visitor = new ReadOnlyVisitor();
        foreach (TSqlStatement statement in script.Batches[0].Statements)
        {
            if (statement is not SelectStatement)
            {
                throw InvalidQuery();
            }

            statement.Accept(visitor);
        }
    }

    // Dapper expands a bare list parameter. Parse its SQL shape without changing the text Dapper executes.
    private static string ExpandListSyntax(IList<TSqlParserToken> tokens)
    {
        var text = new StringBuilder();
        bool afterIn = false;
        foreach (TSqlParserToken token in tokens)
        {
            if (token.TokenType == TSqlTokenType.Go)
            {
                throw InvalidQuery();
            }

            if (token.TokenType is TSqlTokenType.WhiteSpace or TSqlTokenType.SingleLineComment or TSqlTokenType.MultilineComment)
            {
                text.Append(token.Text);
                continue;
            }

            if (afterIn && token.TokenType == TSqlTokenType.Variable)
            {
                text.Append('(').Append(token.Text).Append(')');
            }
            else
            {
                text.Append(token.Text);
            }

            afterIn = token.TokenType == TSqlTokenType.In;
        }

        return text.ToString();
    }

    private static InvalidOperationException InvalidQuery() =>
        new("Query SQL must contain only read-only SELECT statements in a single batch.");

    private sealed class ReadOnlyVisitor : TSqlConcreteFragmentVisitor
    {
        public override void ExplicitVisit(SelectStatement node)
        {
            if (node.Into is not null)
            {
                throw InvalidQuery();
            }

            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(SelectSetVariable node) => throw InvalidQuery();
        public override void ExplicitVisit(NextValueForExpression node) => throw InvalidQuery();
        public override void ExplicitVisit(DataModificationTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenQueryTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenRowsetTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(InternalOpenRowset node) => throw InvalidQuery();
        public override void ExplicitVisit(BulkOpenRowset node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenRowsetCosmos node) => throw InvalidQuery();
        public override void ExplicitVisit(SchemaObjectName node)
        {
            if (node.ServerIdentifier is not null || node.DatabaseIdentifier is not null)
            {
                throw InvalidQuery();
            }

            base.ExplicitVisit(node);
        }
    }
}
