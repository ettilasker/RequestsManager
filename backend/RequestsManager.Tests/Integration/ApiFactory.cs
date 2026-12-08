using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using RequestsManager.Api.Data;

namespace RequestsManager.Tests.Integration;

/// <summary>
/// מרים את ה-API האמיתי בזיכרון (TestServer) מול קובץ SQLite זמני ונפרד לכל מופע.
/// אותו Pipeline, אותה DI ואותן Migrations כמו בייצור. רק מקור הנתונים מוחלף,
/// ונטענות 500 רשומות דטרמיניסטיות במקום 100,000 (זמן ריצה קצר).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const int SeedCount = 500;

    public static JsonSerializerOptions Json { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"requests-tests-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:RequestsDb", $"Data Source={_databasePath}");
        builder.UseSetting("Seeding:RecordCount", SeedCount.ToString());
    }

    /// <summary>גישה ישירה ל-DB, כדי לאמת את מה שה-API החזיר מול מה שבאמת נשמר.</summary>
    public async Task<T> QueryDbAsync<T>(Func<AppDbContext, Task<T>> query)
    {
        await using var scope = Services.CreateAsyncScope();
        return await query(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        // סגירת החיבורים הפתוחים ב-Pool, ואז מחיקת קבצי ה-DB הזמניים.
        SqliteConnection.ClearAllPools();
        foreach (var file in new[] { _databasePath, $"{_databasePath}-wal", $"{_databasePath}-shm" })
        {
            try { File.Delete(file); }
            catch (IOException) { /* קובץ זמני; לא נכשיל בדיקה בגלל ניקוי */ }
        }
    }
}
