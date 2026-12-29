using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.Logging.Abstractions;
using OrderPro.BuildingBlocks.Application.Data;
using OrderPro.BuildingBlocks.Infrastructure.Data.Queries;

namespace OrderPro.ArchitectureTests.Layers;

public sealed class SharedReadBatchTests
{
    private const string Select = "SELECT Value FROM [sample].Rows;";

    [Fact]
    public async Task Reads_one_buffered_set()
    {
        await using var db = new BatchConnection(Table(4, 5));
        IReadOnlyList<int> rows = await Execute(db, Select, QueryResultSet.Read<int>());

        Assert.Equal([4, 5], rows);
        AssertDisposed(db);
    }

    [Fact]
    public async Task Reads_three_sets_in_order_with_an_empty_middle_set()
    {
        await using var db = new BatchConnection(Table(7), Table<string>(), Table(12L));
        ((IReadOnlyList<int> first, IReadOnlyList<string> second), IReadOnlyList<long> third) = await Execute(db, Select + Select + Select,
            QueryResultSet.Read<int>().Then(QueryResultSet.Read<string>()).Then(QueryResultSet.Read<long>()));

        Assert.Equal(7, Assert.Single(first));
        Assert.Empty(second);
        Assert.Equal(12L, Assert.Single(third));
        AssertDisposed(db);
    }

    [Fact]
    public async Task Maps_six_sets_from_one_command_without_a_transaction()
    {
        var id = Guid.NewGuid();
        await using var db = new BatchConnection(Table(1), Table("two"), Table(3L), Table(true), Table(5m), Table(id));
        QueryResultSet<(int, string, long, bool, decimal, Guid)> mapping = QueryResultSet.Read<int>()
            .Then(QueryResultSet.Read<string>())
            .Then(QueryResultSet.Read<long>())
            .Then(QueryResultSet.Read<bool>())
            .Then(QueryResultSet.Read<decimal>())
            .Then(QueryResultSet.Read<Guid>())
            .Select(sets =>
            {
                (((((IReadOnlyList<int> a, IReadOnlyList<string> b), IReadOnlyList<long> c), IReadOnlyList<bool> d), IReadOnlyList<decimal> e), IReadOnlyList<Guid> f) = sets;
                return (a.Single(), b.Single(), c.Single(), d.Single(), e.Single(), f.Single());
            });

        Assert.Equal((1, "two", 3L, true, 5m, id),
            await Execute(db, string.Concat(Enumerable.Repeat(Select, 6)), mapping));
        AssertDisposed(db);
    }

    [Theory]
    [InlineData(true, "fewer")]
    [InlineData(false, "more")]
    public async Task Rejects_result_set_count_mismatches(bool missing, string explanation)
    {
        using DataTable first = Table(1);
        using DataTable second = Table(2);
        using DataTable third = Table(3);
        await using var db = new BatchConnection(missing ? [first] : [first, second, third]);
        InvalidOperationException error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Execute(db, Select + Select, QueryResultSet.Read<int>().Then(QueryResultSet.Read<int>())));

        Assert.Contains(explanation, error.Message, StringComparison.Ordinal);
        AssertDisposed(db);
    }

    [Fact]
    public async Task Mapping_exception_propagates_and_disposes_remaining_results()
    {
        await using var db = new BatchConnection(Table(1), Table(2));
        var expected = new FormatException("Mapping failed.");
        QueryResultSet<int> mapping = QueryResultSet.Read<int>().Select<int>(_ => throw expected);

        Assert.Same(expected, await Assert.ThrowsAsync<FormatException>(() => Execute(db, Select + Select, mapping)));
        AssertDisposed(db);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Observes_cancellation_during_command_execution_or_result_reading(bool duringExecution)
    {
        using var cancellation = new CancellationTokenSource();
        await using var db = new BatchConnection(Table(1));
        void Cancel(CancellationToken token)
        {
            Assert.Equal(cancellation.Token, token);
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
        }

        if (duringExecution)
        {
            db.OnExecute = Cancel;
        }
        else
        {
            db.OnRead = Cancel;
        }

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Create(db).QueryBatchAsync(QueryConsistency.Eventual, "Sample.Batch", Select, null, QueryResultSet.Read<int>(), cancellation.Token));

        Assert.True(cancellation.IsCancellationRequested);
        AssertDisposed(db, readerCreated: !duringExecution);
    }

    [Theory]
    [InlineData("UPDATE [sample].Rows SET Value = 2;")]
    [InlineData("CREATE TABLE [sample].Other (Id int);")]
    [InlineData("SELECT Value FROM [other].Rows;")]
    public async Task Validates_the_whole_batch_before_opening_a_connection(string finalStatement)
    {
        await using var db = new BatchConnection(Table(1));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Execute(db, Select + finalStatement, QueryResultSet.Read<int>()));

        Assert.Equal(0, db.Opens);
        Assert.Equal(0, db.Executions);
    }

    [Fact]
    public async Task Existing_query_and_detail_keep_their_read_behavior()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        await using var queryConnection = new BatchConnection(Table(3));
        Assert.Equal(3, Assert.Single(await Create(queryConnection)
            .QueryAsync<int>(QueryConsistency.Eventual, "Sample.Query", Select, null, token)));
        AssertDisposed(queryConnection);

        using var headerTable = new DataTable();
        headerTable.Columns.Add("Value", typeof(int));
        headerTable.Rows.Add(42);
        await using var detailConnection = new BatchConnection(headerTable, Table(2), Table("related"));
        (Header? header, IReadOnlyList<int> children, IReadOnlyList<string> related) = await Create(detailConnection)
            .QueryDetailAsync<Header, int, string>(QueryConsistency.Eventual, "Sample.Detail", Select + Select + Select, null, token);
        Assert.Equal(new Header(42), header);
        Assert.Equal(2, Assert.Single(children));
        Assert.Equal("related", Assert.Single(related));
        AssertDisposed(detailConnection);
    }

    private static Task<T> Execute<T>(BatchConnection db, string sql, QueryResultSet<T> mapping) =>
        Create(db).QueryBatchAsync(QueryConsistency.Eventual, "Sample.Batch", sql, null, mapping, TestContext.Current.CancellationToken);

    private static DapperQueryExecutor<SampleModule> Create(BatchConnection db) =>
        new(db, new ModuleQueryOptions<SampleModule>("Sample", "sample", 23, int.MaxValue),
            NullLogger<DapperQueryExecutor<SampleModule>>.Instance, null);

    private static void AssertDisposed(BatchConnection db, bool readerCreated = true)
    {
        Assert.Equal(1, db.Opens);
        Assert.Equal(1, db.Executions);
        Assert.Equal(23, db.Timeout);
        Assert.True(db.ConnectionDisposed);
        Assert.True(db.CommandDisposed);
        if (readerCreated)
        {
            Assert.True(db.Reader?.IsClosed);
        }
        else
        {
            Assert.Null(db.Reader);
        }
    }

    private static DataTable Table<T>(params T[] values)
    {
        var table = new DataTable();
        table.Columns.Add("Value", typeof(T));
        foreach (T value in values)
        {
            DataRow row = table.NewRow();
            row[0] = value;
            table.Rows.Add(row);
        }

        return table;
    }

    private sealed class SampleModule;
    private sealed record Header(int Value);

    private sealed class BatchConnection(params DataTable[] tables) : DbConnection, IDbConnectionFactory
    {
        public int Opens { get; private set; }
        public int Executions { get; private set; }
        public int Timeout { get; private set; }
        public bool ConnectionDisposed { get; private set; }
        public bool CommandDisposed { get; private set; }
        public DataTableReader? Reader { get; private set; }
        public Action<CancellationToken>? OnExecute { get; set; }
        public Action<CancellationToken>? OnRead { get; set; }
        [AllowNull]
        public override string ConnectionString { get; set; } = "";
        public override string Database => "test";
        public override string DataSource => "test";
        public override string ServerVersion => "1";
        public override ConnectionState State => ConnectionDisposed ? ConnectionState.Closed : ConnectionState.Open;

        public ValueTask<DbConnection> OpenConnectionAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Opens++;
            return ValueTask.FromResult<DbConnection>(this);
        }

        public override void Open() => throw new InvalidOperationException("The read factory already opened the connection.");
        public override void Close() { }
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => new BatchCommand(this);

        protected override void Dispose(bool disposing)
        {
            if (disposing && !ConnectionDisposed)
            {
                foreach (DataTable table in tables)
                {
                    table.Dispose();
                }
            }

            ConnectionDisposed = true;
            base.Dispose(disposing);
        }

        private sealed class BatchCommand(BatchConnection owner) : DbCommand
        {
            [AllowNull]
            public override string CommandText { get; set; } = "";
            public override int CommandTimeout { get; set; }
            public override CommandType CommandType { get; set; }
            public override bool DesignTimeVisible { get; set; }
            public override UpdateRowSource UpdatedRowSource { get; set; }
            protected override DbConnection? DbConnection { get; set; } = owner;
            protected override DbTransaction? DbTransaction { get; set; }
            protected override DbParameterCollection DbParameterCollection => throw new NotSupportedException();
            protected override DbParameter CreateDbParameter() => throw new NotSupportedException();
            public override void Cancel() { }
            public override void Prepare() => throw new NotSupportedException();
            public override int ExecuteNonQuery() => throw new NotSupportedException();
            public override object ExecuteScalar() => throw new NotSupportedException();
            protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();

            protected override Task<DbDataReader> ExecuteDbDataReaderAsync(
                CommandBehavior behavior, CancellationToken cancellationToken)
            {
                owner.Executions++;
                owner.Timeout = CommandTimeout;
                owner.OnExecute?.Invoke(cancellationToken);
                var reader = new DataTableReader(owner.GetTables());
                owner.Reader = reader;
                return Task.FromResult<DbDataReader>(new BatchReader(reader, owner.OnRead));
            }

            protected override void Dispose(bool disposing)
            {
                owner.CommandDisposed = true;
                base.Dispose(disposing);
            }
        }

        private DataTable[] GetTables() => tables;
    }

    private sealed class BatchReader(DbDataReader reader, Action<CancellationToken>? onRead) : DbDataReader
    {
        public override object this[int ordinal] => reader[ordinal];
        public override object this[string name] => reader[name];
        public override int Depth => reader.Depth;
        public override int FieldCount => reader.FieldCount;
        public override bool HasRows => reader.HasRows;
        public override bool IsClosed => reader.IsClosed;
        public override int RecordsAffected => reader.RecordsAffected;
        public override bool Read() => reader.Read();
        public override bool NextResult() => reader.NextResult();
        public override bool IsDBNull(int ordinal) => reader.IsDBNull(ordinal);
        public override object GetValue(int ordinal) => reader.GetValue(ordinal);
        public override int GetValues(object[] values) => reader.GetValues(values);
        public override string GetName(int ordinal) => reader.GetName(ordinal);
        public override int GetOrdinal(string name) => reader.GetOrdinal(name);
        public override string GetDataTypeName(int ordinal) => reader.GetDataTypeName(ordinal);
        public override Type GetFieldType(int ordinal) => reader.GetFieldType(ordinal);
        public override bool GetBoolean(int ordinal) => reader.GetBoolean(ordinal);
        public override byte GetByte(int ordinal) => reader.GetByte(ordinal);
        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length) =>
            reader.GetBytes(ordinal, dataOffset, buffer, bufferOffset, length);
        public override char GetChar(int ordinal) => reader.GetChar(ordinal);
        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length) =>
            reader.GetChars(ordinal, dataOffset, buffer, bufferOffset, length);
        public override Guid GetGuid(int ordinal) => reader.GetGuid(ordinal);
        public override short GetInt16(int ordinal) => reader.GetInt16(ordinal);
        public override int GetInt32(int ordinal) => reader.GetInt32(ordinal);
        public override long GetInt64(int ordinal) => reader.GetInt64(ordinal);
        public override float GetFloat(int ordinal) => reader.GetFloat(ordinal);
        public override double GetDouble(int ordinal) => reader.GetDouble(ordinal);
        public override string GetString(int ordinal) => reader.GetString(ordinal);
        public override decimal GetDecimal(int ordinal) => reader.GetDecimal(ordinal);
        public override DateTime GetDateTime(int ordinal) => reader.GetDateTime(ordinal);
        public override System.Collections.IEnumerator GetEnumerator() => reader.GetEnumerator();

        public override Task<bool> ReadAsync(CancellationToken cancellationToken)
        {
            onRead?.Invoke(cancellationToken);
            return reader.ReadAsync(cancellationToken);
        }

        public override Task<bool> NextResultAsync(CancellationToken cancellationToken) =>
            reader.NextResultAsync(cancellationToken);

        public override void Close() => reader.Close();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                reader.Dispose();
            }
            base.Dispose(disposing);
        }


    }
}
