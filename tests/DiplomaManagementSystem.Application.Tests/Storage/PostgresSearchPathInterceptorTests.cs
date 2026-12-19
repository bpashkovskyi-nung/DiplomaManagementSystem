using System.Data;
using System.Data.Common;
using System.Diagnostics.CodeAnalysis;

using DiplomaManagementSystem.Infrastructure.Persistence;

namespace DiplomaManagementSystem.Application.Tests.Storage;

public sealed class PostgresSearchPathInterceptorTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ConnectionOpened_SetsPublicSearchPathAndDisposesCommand(bool asynchronous)
    {
        using RecordingConnection connection = new();
        PostgresSearchPathInterceptor interceptor = new();

        if (asynchronous)
        {
            await interceptor.ConnectionOpenedAsync(connection, null!, TestContext.Current.CancellationToken);
        }
        else
        {
            interceptor.ConnectionOpened(connection, null!);
        }

        Assert.NotNull(connection.LastCommand);
        Assert.Equal("SET search_path TO public", connection.LastCommand.CommandText);
        Assert.True(connection.LastCommand.Executed);
        Assert.True(connection.LastCommand.Disposed);
        Assert.Equal(asynchronous, connection.LastCommand.ExecutedAsync);
    }

    private sealed class RecordingConnection : DbConnection
    {
        public RecordingCommand? LastCommand { get; private set; }
        [AllowNull] public override string ConnectionString { get; set; } = "";
        public override string Database => "test";
        public override string DataSource => "test";
        public override string ServerVersion => "test";
        public override ConnectionState State => ConnectionState.Open;
        public override void ChangeDatabase(string databaseName) => throw new NotSupportedException();
        public override void Close() { }
        public override void Open() { }
        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel) => throw new NotSupportedException();
        protected override DbCommand CreateDbCommand() => LastCommand = new RecordingCommand();
    }

    private sealed class RecordingCommand : DbCommand
    {
        public bool Executed { get; private set; }
        public bool ExecutedAsync { get; private set; }
        public bool Disposed { get; private set; }
        [AllowNull] public override string CommandText { get; set; } = "";
        public override int CommandTimeout { get; set; }
        public override CommandType CommandType { get; set; }
        public override bool DesignTimeVisible { get; set; }
        public override UpdateRowSource UpdatedRowSource { get; set; }
        protected override DbConnection? DbConnection { get; set; }
        protected override DbTransaction? DbTransaction { get; set; }
        protected override DbParameterCollection DbParameterCollection => throw new NotSupportedException();
        public override void Cancel() => throw new NotSupportedException();
        public override int ExecuteNonQuery() { Executed = true; return 0; }
        public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ExecutedAsync = true;
            return Task.FromResult(ExecuteNonQuery());
        }
        public override object ExecuteScalar() => throw new NotSupportedException();
        public override void Prepare() => throw new NotSupportedException();
        protected override DbParameter CreateDbParameter() => throw new NotSupportedException();
        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { Disposed = true; base.Dispose(disposing); }
    }
}
