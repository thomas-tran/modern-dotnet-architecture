using System.Data;
using System.Data.Common;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace ServiceMind.ServiceDesk;

internal sealed class Sql
{
    private readonly string? file;
    private readonly NpgsqlDataSource? postgres;

    public Sql(string file) => this.file = file;
    public Sql(NpgsqlDataSource postgres) => this.postgres = postgres;
    public bool IsPostgres => postgres is not null;

    private DbConnection Open()
    {
        if (postgres is not null) return postgres.OpenConnection();
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = file, ForeignKeys = true, DefaultTimeout = 5
        }.ToString());
        connection.Open();
        return connection;
    }

    public T Read<T>(Func<Session, T> action)
    {
        using var connection = Open();
        using var transaction = connection is SqliteConnection sqlite
            ? (DbTransaction)sqlite.BeginTransaction(deferred: true)
            : connection.BeginTransaction(IsolationLevel.RepeatableRead);
        return action(new(connection, transaction));
    }

    public T Write<T>(Func<Session, T> action)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var connection = Open();
                using var transaction = connection is SqliteConnection sqlite
                    ? (DbTransaction)sqlite.BeginTransaction(deferred: false)
                    : connection.BeginTransaction(IsolationLevel.Serializable);
                var result = action(new(connection, transaction));
                transaction.Commit();
                return result;
            }
            catch (PostgresException error) when (attempt < 3 && error.SqlState is
                PostgresErrorCodes.SerializationFailure or PostgresErrorCodes.DeadlockDetected
                or PostgresErrorCodes.UniqueViolation)
            {
                // These delegates only write database records. No provider call runs inside a retried transaction.
                Thread.Sleep(Random.Shared.Next(8, 30) * (attempt + 1));
            }
        }
    }

    internal sealed class Session(DbConnection connection, DbTransaction transaction)
    {
        public int Execute(string sql, params object?[] values)
        {
            using var command = Prepare(sql, values);
            return command.ExecuteNonQuery();
        }

        public object? Scalar(string sql, params object?[] values)
        {
            using var command = Prepare(sql, values);
            var result = command.ExecuteScalar();
            return result is DBNull ? null : result;
        }

        public List<T> Query<T>(string sql, Func<DbDataReader, T> read, params object?[] values)
        {
            using var command = Prepare(sql, values);
            using var rows = command.ExecuteReader();
            var result = new List<T>();
            while (rows.Read()) result.Add(read(rows));
            return result;
        }

        private DbCommand Prepare(string sql, object?[] values)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = connection is NpgsqlConnection ? sql.Replace("$p", "@p", StringComparison.Ordinal) : sql;
            for (var index = 0; index < values.Length; index++)
            {
                var parameter = command.CreateParameter();
                parameter.ParameterName = $"p{index}";
                parameter.Value = values[index] switch
                {
                    bool flag => flag ? 1 : 0,
                    null => DBNull.Value,
                    var value => value
                };
                if (values[index] is null && parameter is NpgsqlParameter npgsql)
                    npgsql.NpgsqlDbType = NpgsqlTypes.NpgsqlDbType.Unknown;
                command.Parameters.Add(parameter);
            }
            return command;
        }
    }
}
