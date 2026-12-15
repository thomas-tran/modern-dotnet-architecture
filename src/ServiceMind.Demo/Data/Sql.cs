using Microsoft.Data.Sqlite;

namespace ServiceMind.Demo;

internal sealed class Sql(string file)
{
    private SqliteConnection Open()
    {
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
        using var transaction = connection.BeginTransaction(deferred: true);
        return action(new(connection, transaction));
    }

    public T Write<T>(Func<Session, T> action)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var result = action(new(connection, transaction));
        transaction.Commit();
        return result;
    }

    internal sealed class Session(SqliteConnection connection, SqliteTransaction transaction)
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

        public List<T> Query<T>(string sql, Func<SqliteDataReader, T> read, params object?[] values)
        {
            using var command = Prepare(sql, values);
            using var rows = command.ExecuteReader();
            var result = new List<T>();
            while (rows.Read()) result.Add(read(rows));
            return result;
        }

        private SqliteCommand Prepare(string sql, object?[] values)
        {
            var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            for (int index = 0; index < values.Length; index++)
                command.Parameters.AddWithValue($"$p{index}", values[index] ?? DBNull.Value);
            return command;
        }
    }
}
