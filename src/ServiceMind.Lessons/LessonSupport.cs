using Microsoft.Data.Sqlite;

namespace ServiceMind.Lessons;

internal static class Check
{
    public static void That(bool condition, string message)
    {
        if (!condition) throw new LessonFailure(message);
    }

    public static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T error) { return error; }
        throw new LessonFailure($"Expected {typeof(T).Name}.");
    }
}

internal sealed class LessonFailure(string message) : Exception(message);
internal sealed class InterruptedLesson(string message) : Exception(message);

internal static class LabSql
{
    public static SqliteConnection Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Pooling = false,
            DefaultTimeout = 10
        }.ToString());
        connection.Open();
        return connection;
    }

    public static SqliteCommand Command(SqliteConnection connection,
        SqliteTransaction? transaction, string sql,
        params (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }

    public static int Execute(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteNonQuery();
    }

    public static object? Scalar(SqliteConnection connection, SqliteTransaction? transaction,
        string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(connection, transaction, sql, parameters);
        return command.ExecuteScalar();
    }

    public static long Count(SqliteConnection connection, string table) =>
        Convert.ToInt64(Scalar(connection, null, $"SELECT count(*) FROM {table}"));
}

internal sealed class TemporaryLab : IDisposable
{
    private readonly string root = Path.GetFullPath(Path.GetTempPath());
    public string DirectoryPath { get; }
    public string DatabasePath => Path.Combine(DirectoryPath, "lesson.db");

    public TemporaryLab()
    {
        DirectoryPath = Path.Combine(root, $"servicemind-lessons-{Guid.NewGuid():N}");
        Directory.CreateDirectory(DirectoryPath);
    }

    public void Dispose()
    {
        var full = Path.GetFullPath(DirectoryPath);
        var comparison = OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!string.Equals(Directory.GetParent(full)?.FullName,
                Path.TrimEndingDirectorySeparator(root), comparison) ||
            !Path.GetFileName(full).StartsWith("servicemind-lessons-", StringComparison.Ordinal))
            throw new InvalidOperationException("Temporary cleanup scope changed.");
        Directory.Delete(full, recursive: true);
    }
}
