using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RequestsManager.Api.Data.Seeding;

namespace RequestsManager.Api.Data;

public static class DatabaseSetup
{
    public const string ConnectionStringName = "RequestsDb";

    /// <summary>
    /// נתיב יחסי של קובץ ה-DB מחושב ביחס לתיקיית הפרויקט (ContentRoot),
    /// כך שהקובץ נוצר באותו מקום בלי קשר לתיקייה שממנה מריצים.
    /// </summary>
    public static string BuildConnectionString(IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString(ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is missing.");

        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (builder.Mode != SqliteOpenMode.Memory && !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.Combine(environment.ContentRootPath, builder.DataSource);
            Directory.CreateDirectory(Path.GetDirectoryName(builder.DataSource)!);
        }

        return builder.ToString();
    }

    /// <summary>
    /// מריץ Migrations ויוצר נתוני בדיקה אם הטבלה ריקה.
    /// reseed = true ⇒ מוחק את כל הנתונים ויוצר אותם מחדש (הפעלה עם הארגומנט --reseed).
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app, bool reseed, CancellationToken cancellationToken = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var seedingOptions = scope.ServiceProvider.GetRequiredService<IOptions<SeedingOptions>>().Value;

        await db.Database.MigrateAsync(cancellationToken);

        // WAL: קוראים לא נחסמים בזמן כתיבה וכותב לא נחסם ע"י קוראים –
        // חשוב כשכמה משתמשים עובדים במקביל. ההגדרה נשמרת בקובץ ה-DB.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode = WAL;", cancellationToken);

        var isEmpty = !await db.Requests.AnyAsync(cancellationToken);
        if (reseed || (seedingOptions.Enabled && isEmpty))
        {
            var seeder = scope.ServiceProvider.GetRequiredService<DataSeeder>();
            await seeder.SeedAsync(clearExisting: !isEmpty, cancellationToken);
        }

        await UpdateStatisticsAsync(db, cancellationToken);
    }

    /// <summary>
    /// ANALYZE: אוסף סטטיסטיקות (sqlite_stat1) על התפלגות הערכים באינדקסים, כדי שה-Query Planner
    /// יבחר נכון בין אינדקסים, למשל שלא ישתמש באינדקס על Status (4 ערכים בלבד) כשסריקה עדיפה.
    /// רץ בעליית השרת, אחרי ה-Seed (כ-100ms על 100,000 רשומות).
    /// </summary>
    public static Task UpdateStatisticsAsync(AppDbContext db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync("ANALYZE;", cancellationToken);
}
