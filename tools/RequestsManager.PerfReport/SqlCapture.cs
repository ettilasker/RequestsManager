using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace RequestsManager.PerfReport;

public sealed record CapturedCommand(string Sql, IReadOnlyList<(string Name, object? Value)> Parameters);

/// <summary>
/// לוכד את פקודות ה-SQL ש-EF Core שולח בפועל (כולל פרמטרים), כדי לבחון בדיוק
/// את השאילתות שה-API מריץ, ולא גרסה שנכתבה ידנית.
/// </summary>
public sealed class SqlCapture : DbCommandInterceptor
{
    private List<CapturedCommand>? _commands;

    public void Start() => _commands = [];

    public IReadOnlyList<CapturedCommand> Stop()
    {
        var commands = _commands ?? [];
        _commands = null;
        return commands;
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        _commands?.Add(new CapturedCommand(
            command.CommandText,
            [.. command.Parameters.Cast<DbParameter>().Select(p => (p.ParameterName, p.Value))]));
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }
}

public static class QueryPlan
{
    /// <summary>מריץ EXPLAIN QUERY PLAN על פקודה שנלכדה, עם אותם פרמטרים, ומחזיר את העץ כטקסט מוזח.</summary>
    public static async Task<string> ExplainAsync(string connectionString, CapturedCommand command)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var explain = connection.CreateCommand();
        explain.CommandText = "EXPLAIN QUERY PLAN " + command.Sql;
        foreach (var (name, value) in command.Parameters)
        {
            explain.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        // כל שורה: id, parent, notused, detail. העומק נגזר משרשרת ה-parent.
        var depth = new Dictionary<long, int> { [0] = -1 };
        var lines = new List<string>();
        await using var reader = await explain.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            var id = reader.GetInt64(0);
            var parent = reader.GetInt64(1);
            depth[id] = depth.GetValueOrDefault(parent, -1) + 1;
            lines.Add($"{new string(' ', depth[id] * 2)}{reader.GetString(3)}");
        }

        return string.Join('\n', lines);
    }
}
