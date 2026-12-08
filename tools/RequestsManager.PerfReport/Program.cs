using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RequestsManager.Api.Caching;
using RequestsManager.Api.Data;
using RequestsManager.Api.Data.Seeding;
using RequestsManager.Api.Domain;
using RequestsManager.Api.Dtos;
using RequestsManager.Api.Services;
using RequestsManager.PerfReport;

// ---------------------------------------------------------------------------------------------
// מדידת ביצועים לשחזור: בונה DB זמני עם 100,000 רשומות (אותו Seed כמו האפליקציה), מריץ את
// השאילתות האמיתיות של ה-API דרך אותו קוד Service, ומודד אותן פעמיים: עם האינדקסים שה-Migrations
// יוצרים, ואחרי מחיקתם. לכל שאילתה נשמר גם ה-SQL ש-EF שלח ו-EXPLAIN QUERY PLAN שלו.
//
//   dotnet run -c Release --project tools/RequestsManager.PerfReport [-- <output.md>]
// ---------------------------------------------------------------------------------------------

const int warmupRuns = 3;
const int measuredRuns = 15;
const int writeSamples = 100;

var outputPath = args.Length > 0 ? args[0] : Path.Combine("docs", "perf-results.md");
var databasePath = Path.Combine(Path.GetTempPath(), $"requests-perf-{Guid.NewGuid():N}.db");
var connectionString = new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString();
var capture = new SqlCapture();
var summaryCache = new SummaryCache(new MemoryCache(new MemoryCacheOptions()), NullLogger<SummaryCache>.Instance);

AppDbContext CreateContext() =>
    new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connectionString).AddInterceptors(capture).Options);

Scenario[] scenarios =
[
    new("S1", "רשימה – עמוד ראשון (ברירת מחדל)", "GET /api/requests",
        s => s.GetPageAsync(new RequestListQuery(), default)),
    new("S2", "סינון סטטוס + עדיפות", "?status=New&status=InProgress&priority=High",
        s => s.GetPageAsync(new RequestListQuery { Status = [RequestStatus.New, RequestStatus.InProgress], Priority = [RequestPriority.High] }, default)),
    new("S3", "סינון מטפל + טווח תאריכים", "?assignedTo=דנה כהן&createdFrom=2026-01-01&createdTo=2026-04-01",
        s => s.GetPageAsync(new RequestListQuery
        {
            AssignedTo = "דנה כהן",
            CreatedFrom = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            CreatedTo = new DateTimeOffset(2026, 4, 1, 0, 0, 0, TimeSpan.Zero)
        }, default)),
    new("S4", "סינון ארגון (התאמה מדויקת)", "?organizationName=כרמל תקשורת אגודה שיתופית",
        s => s.GetPageAsync(new RequestListQuery { OrganizationName = "כרמל תקשורת אגודה שיתופית" }, default)),
    new("S5", "חיפוש טקסט חופשי", "?search=ערעור",
        s => s.GetPageAsync(new RequestListQuery { Search = "ערעור" }, default)),
    new("S6", "מיון לפי שם ארגון", "?sortBy=organizationName&sortDirection=asc",
        s => s.GetPageAsync(new RequestListQuery { SortBy = RequestSortField.OrganizationName, SortDirection = SortDirection.Asc }, default)),
    new("S7", "עמוד עמוק (OFFSET גדול)", "?page=900&pageSize=100",
        s => s.GetPageAsync(new RequestListQuery { Page = 900, PageSize = 100 }, default)),
    new("S8", "נתונים מסכמים (בלי Cache)", "GET /api/requests/summary",
        s => { summaryCache.Invalidate(); return s.GetSummaryAsync(default); }),
    new("S9", "ערכי סינון (DISTINCT)", "GET /api/requests/filter-options",
        s => s.GetFilterOptionsAsync(default)),
];

try
{
    Console.WriteLine($"Building a temporary database with {new SeedingOptions().RecordCount:N0} requests...");
    await PrepareDatabaseAsync();

    var indexes = await ListQueryIndexesAsync();
    Console.WriteLine($"Measuring WITH {indexes.Count} query indexes: {string.Join(", ", indexes.Select(i => i.Name))}");
    var withIndexes = await MeasureAsync();

    await DropIndexesAsync(indexes);
    Console.WriteLine("Measuring WITHOUT query indexes...");
    var withoutIndexes = await MeasureAsync();

    var report = BuildReport(indexes, withoutIndexes, withIndexes);
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
    await File.WriteAllTextAsync(outputPath, report, new UTF8Encoding(false));
    Console.WriteLine($"Report written to {Path.GetFullPath(outputPath)}");
}
finally
{
    SqliteConnection.ClearAllPools();
    foreach (var file in new[] { databasePath, $"{databasePath}-wal", $"{databasePath}-shm" })
    {
        File.Delete(file);
    }
}

// ---------------------------------------------------------------------------------------------

async Task PrepareDatabaseAsync()
{
    await using var db = CreateContext();
    await db.Database.MigrateAsync();
    await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;");
    var seeder = new DataSeeder(db, Options.Create(new SeedingOptions()), NullLogger<DataSeeder>.Instance);
    await seeder.SeedAsync(clearExisting: false, CancellationToken.None);
    await DatabaseSetup.UpdateStatisticsAsync(db, CancellationToken.None);
}

async Task<List<(string Name, string Sql)>> ListQueryIndexesAsync()
{
    await using var connection = new SqliteConnection(connectionString);
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT name, sql FROM sqlite_master WHERE type = 'index' AND tbl_name = 'Requests' AND name LIKE 'IX_%' ORDER BY name";
    var result = new List<(string, string)>();
    await using var reader = await command.ExecuteReaderAsync();
    while (await reader.ReadAsync()) result.Add((reader.GetString(0), reader.GetString(1)));
    return result;
}

async Task DropIndexesAsync(List<(string Name, string Sql)> indexes)
{
    await using (var connection = new SqliteConnection(connectionString))
    {
        await connection.OpenAsync();
        foreach (var (name, _) in indexes)
        {
            // שמות אינדקסים לא ניתנים כפרמטר ב-SQL; השם מגיע מ-sqlite_master ומאומת שהוא מזהה תקין.
            if (!name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_')) throw new InvalidOperationException($"Unexpected index name: {name}");
            await using var drop = connection.CreateCommand();
            drop.CommandText = $"DROP INDEX \"{name}\";";
            await drop.ExecuteNonQueryAsync();
        }
    }

    await using var db = CreateContext();
    await DatabaseSetup.UpdateStatisticsAsync(db, CancellationToken.None);
}

async Task<Measurement> MeasureAsync()
{
    var reads = new Dictionary<string, ScenarioResult>();
    foreach (var scenario in scenarios)
    {
        // הרצה ראשונה: לכידת ה-SQL שנשלח בפועל.
        capture.Start();
        await RunAsync(scenario);
        var commands = capture.Stop();

        for (var i = 0; i < warmupRuns; i++) await RunAsync(scenario);

        var timings = new List<double>();
        for (var i = 0; i < measuredRuns; i++)
        {
            var stopwatch = Stopwatch.StartNew();
            await RunAsync(scenario);
            timings.Add(stopwatch.Elapsed.TotalMilliseconds);
        }

        var plans = new List<string>();
        foreach (var command in commands) plans.Add(await QueryPlan.ExplainAsync(connectionString, command));

        reads[scenario.Id] = new ScenarioResult(Median(timings), commands, plans);
    }

    return new Measurement(reads, await MeasureStatusUpdatesAsync());
}

async Task RunAsync(Scenario scenario)
{
    await using var db = CreateContext(); // DbContext חדש לכל הרצה, כמו בבקשת HTTP
    await scenario.Run(new RequestQueryService(db, summaryCache, TimeProvider.System));
}

/// <summary>מחיר האינדקסים בצד הכתיבה: עדכון סטטוס בודד (כולל Audit), חציון של 100 עדכונים.</summary>
async Task<double> MeasureStatusUpdatesAsync()
{
    List<(int Id, int Version)> targets;
    await using (var db = CreateContext())
    {
        targets = (await db.Requests.AsNoTracking()
                .Where(r => r.Status == RequestStatus.New)
                .OrderBy(r => r.Id)
                .Take(writeSamples)
                .Select(r => new { r.Id, r.Version })
                .ToListAsync())
            .Select(r => (r.Id, r.Version)).ToList();
    }

    var timings = new List<double>();
    foreach (var (id, version) in targets)
    {
        await using var db = CreateContext();
        var service = new RequestStatusService(db, summaryCache, TimeProvider.System, NullLogger<RequestStatusService>.Instance);
        var stopwatch = Stopwatch.StartNew();
        await service.ChangeStatusAsync([new RequestStatusService.StatusChangeItem(id, version)], RequestStatus.InProgress, "perf", default);
        timings.Add(stopwatch.Elapsed.TotalMilliseconds);
    }

    return Median(timings);
}

string BuildReport(List<(string Name, string Sql)> indexes, Measurement without, Measurement with)
{
    var md = new StringBuilder();
    md.AppendLine("<!-- נוצר אוטומטית ע\"י tools/RequestsManager.PerfReport. אין לערוך ידנית. -->");
    md.AppendLine("# תוצאות מדידה (נוצר אוטומטית)");
    md.AppendLine();
    md.AppendLine($"- רשומות: **{new SeedingOptions().RecordCount:N0}** (Seed {new SeedingOptions().RandomSeed}) · הרצות לכל תרחיש: {warmupRuns} חימום + **{measuredRuns}** נמדדות (חציון)");
    md.AppendLine($"- סביבה: {Environment.OSVersion}, ‏.NET {Environment.Version}, ‏SQLite {SqliteVersion()}, ‏{Environment.ProcessorCount} ליבות");
    md.AppendLine("- הזמן כולל את כל מה שה-Service עושה: בניית השאילתה, הרצה ב-DB והמרה ל-DTO (בלי HTTP).");
    md.AppendLine();
    md.AppendLine("## השוואה");
    md.AppendLine();
    md.AppendLine("| # | תרחיש | קריאת API | בלי אינדקסים (ms) | עם אינדקסים (ms) | פי |");
    md.AppendLine("|---|---|---|---|---|---|");
    foreach (var s in scenarios)
    {
        var before = without.Reads[s.Id].MedianMs;
        var after = with.Reads[s.Id].MedianMs;
        md.AppendLine($"| {s.Id} | {s.Name} | `{s.ApiCall}` | {Ms(before)} | {Ms(after)} | {Ratio(before, after)} |");
    }
    md.AppendLine($"| W | עדכון סטטוס בודד (כתיבה + Audit) | `PATCH /api/requests/{{id}}/status` | {Ms(without.StatusUpdateMs)} | {Ms(with.StatusUpdateMs)} | {Ratio(without.StatusUpdateMs, with.StatusUpdateMs)} |");
    md.AppendLine();
    md.AppendLine("## האינדקסים שנמדדו");
    md.AppendLine();
    md.AppendLine("```sql");
    foreach (var (_, sql) in indexes) md.AppendLine(sql + ";");
    md.AppendLine("```");
    md.AppendLine();
    md.AppendLine("## Query Plans");

    foreach (var s in scenarios)
    {
        md.AppendLine();
        md.AppendLine($"### {s.Id} – {s.Name}");
        md.AppendLine();
        var commands = with.Reads[s.Id].Commands;
        for (var i = 0; i < commands.Count; i++)
        {
            md.AppendLine($"**שאילתה {i + 1}:**");
            md.AppendLine();
            md.AppendLine("```sql");
            md.AppendLine(commands[i].Sql.Trim());
            md.AppendLine("```");
            md.AppendLine();
            md.AppendLine("| בלי אינדקסים | עם אינדקסים |");
            md.AppendLine("|---|---|");
            md.AppendLine($"| <pre>{Html(without.Reads[s.Id].Plans.ElementAtOrDefault(i))}</pre> | <pre>{Html(with.Reads[s.Id].Plans[i])}</pre> |");
            md.AppendLine();
        }
    }

    return md.ToString();
}

string SqliteVersion()
{
    using var connection = new SqliteConnection(connectionString);
    connection.Open();
    using var command = connection.CreateCommand();
    command.CommandText = "SELECT sqlite_version()";
    return (string)command.ExecuteScalar()!;
}

static double Median(List<double> values)
{
    var sorted = values.Order().ToList();
    return sorted[sorted.Count / 2];
}

static string Ms(double value) => value.ToString(value < 10 ? "0.00" : "0.0", CultureInfo.InvariantCulture);

static string Ratio(double before, double after) =>
    after > 0 ? (before / after).ToString("0.0", CultureInfo.InvariantCulture) + "×" : "–";

static string Html(string? text) =>
    (text ?? "").Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("|", "&#124;").Replace("\n", "<br>");

internal sealed record Scenario(string Id, string Name, string ApiCall, Func<RequestQueryService, Task> Run);

internal sealed record ScenarioResult(double MedianMs, IReadOnlyList<CapturedCommand> Commands, List<string> Plans);

internal sealed record Measurement(Dictionary<string, ScenarioResult> Reads, double StatusUpdateMs);
