using System.Text;
using Microsoft.SqlServer.TransactSql.ScriptDom;

namespace OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

public static class ReadOnlySqlValidator
{
    public static void Validate(string sql, string? allowedSchema = null)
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

        foreach (TSqlStatement statement in script.Batches[0].Statements)
        {
            if (statement is not SelectStatement)
            {
                throw InvalidQuery();
            }

            statement.Accept(new ReadOnlyVisitor(allowedSchema));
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

    private sealed class ReadOnlyVisitor(string? allowedSchema) : TSqlConcreteFragmentVisitor
    {
        private readonly HashSet<string> ctes = new(StringComparer.Ordinal);

        public override void ExplicitVisit(SelectStatement node)
        {
            if (node.Into is not null)
            {
                throw InvalidQuery();
            }

            if (allowedSchema is null)
            {
                base.ExplicitVisit(node);
                return;
            }

            node.WithCtesAndXmlNamespaces?.Accept(this);
            node.QueryExpression.Accept(this);
            foreach (ComputeClause clause in node.ComputeClauses)
            {
                clause.Accept(this);
            }

            foreach (OptimizerHint hint in node.OptimizerHints)
            {
                hint.Accept(this);
            }
        }

        public override void ExplicitVisit(SelectSetVariable node) => throw InvalidQuery();
        public override void ExplicitVisit(NextValueForExpression node) => throw InvalidQuery();
        public override void ExplicitVisit(DataModificationTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenQueryTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenRowsetTableReference node) => throw InvalidQuery();
        public override void ExplicitVisit(InternalOpenRowset node) => throw InvalidQuery();
        public override void ExplicitVisit(BulkOpenRowset node) => throw InvalidQuery();
        public override void ExplicitVisit(OpenRowsetCosmos node) => throw InvalidQuery();
        public override void ExplicitVisit(AdHocTableReference node) => throw InvalidQuery();

        public override void ExplicitVisit(SqlDataTypeReference node)
        {
            // ScriptDom represents a built-in type name as a SchemaObjectName in CAST and CONVERT.
            if (node.Name is not { Identifiers.Count: 1 })
            {
                base.ExplicitVisit(node);
            }
        }

        public override void ExplicitVisit(WithCtesAndXmlNamespaces node)
        {
            if (allowedSchema is null)
            {
                base.ExplicitVisit(node);
                return;
            }

            node.XmlNamespaces?.Accept(this);
            foreach (CommonTableExpression cte in node.CommonTableExpressions)
            {
                // Recursive references may use the current name. Later CTE names are not in scope.
                ctes.Add(cte.ExpressionName.Value);
                cte.Accept(this);
            }
        }

        public override void ExplicitVisit(FunctionCall node)
        {
            // Permit only these SQL Server geometry built-ins, rooted in a built-in constructor.
            // Visit constructor arguments and instance operands so object ownership still applies.
            if (allowedSchema is not null && IsGeometryCall(node))
            {
                if (node.CallTarget is ExpressionCallTarget expression)
                {
                    expression.Expression.Accept(this);
                }
                foreach (ScalarExpression parameter in node.Parameters)
                {
                    parameter.Accept(this);
                }
                return;
            }

            // SQL Server scalar UDFs must be schema-qualified. Unqualified calls are built-ins.
            if (allowedSchema is not null && node.CallTarget is not null
                && (node.CallTarget is not MultiPartIdentifierCallTarget target
                    || target.MultiPartIdentifier.Identifiers.Count != 1
                    || target.MultiPartIdentifier.Identifiers[0].Value != allowedSchema))
            {
                throw InvalidSchema();
            }

            base.ExplicitVisit(node);
        }

        private static bool IsGeometryCall(FunctionCall node) => node.CallTarget switch
        {
            UserDefinedTypeCallTarget target => target.SchemaObjectName.Identifiers.Count == 1
                && target.SchemaObjectName.BaseIdentifier.Value.Equals("geometry", StringComparison.OrdinalIgnoreCase)
                && node.FunctionName.Value is "STGeomFromText" or "Point",
            ExpressionCallTarget { Expression: FunctionCall constructor } =>
                IsGeometryCall(constructor) && node.FunctionName.Value is "STIsValid" or "STArea" or "STIntersection" or "STIntersects",
            _ => false
        };

        public override void ExplicitVisit(SchemaObjectFunctionTableReference node)
        {
            if (allowedSchema is not null && node.SchemaObject.SchemaIdentifier?.Value != allowedSchema)
            {
                throw InvalidSchema();
            }

            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(BuiltInFunctionTableReference node)
        {
            if (allowedSchema is not null && !node.Name.Value.Equals("STRING_SPLIT", StringComparison.OrdinalIgnoreCase)
                && !node.Name.Value.Equals("GENERATE_SERIES", StringComparison.OrdinalIgnoreCase))
            {
                throw InvalidSchema();
            }

            base.ExplicitVisit(node);
        }

        public override void ExplicitVisit(SchemaObjectName node)
        {
            if (node.ServerIdentifier is not null || node.DatabaseIdentifier is not null)
            {
                throw InvalidQuery();
            }

            if (allowedSchema is not null
                && (node.SchemaIdentifier is null ? !ctes.Contains(node.BaseIdentifier.Value) : node.SchemaIdentifier.Value != allowedSchema))
            {
                throw InvalidSchema();
            }

            base.ExplicitVisit(node);
        }

        private static InvalidOperationException InvalidSchema() =>
            new("Query SQL must qualify database objects with the owning module schema. Only CTEs and approved built-in functions may be unqualified.");
    }
}
