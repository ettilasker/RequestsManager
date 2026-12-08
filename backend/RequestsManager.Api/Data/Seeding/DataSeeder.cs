using System.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace RequestsManager.Api.Data.Seeding;

/// <summary>
/// טוען את נתוני הבדיקה ל-DB.
/// ההכנסה נעשית ב-ADO.NET עם פקודה אחת שעושה בה שימוש חוזר בתוך טרנזקציה אחת,
/// ולא דרך EF Change Tracking: 100,000 רשומות נטענות בשניות בודדות במקום עשרות שניות.
/// </summary>
public sealed class DataSeeder(AppDbContext db, IOptions<SeedingOptions> options, ILogger<DataSeeder> logger)
{
    public async Task SeedAsync(bool clearExisting, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var stopwatch = Stopwatch.StartNew();
        var requests = SeedDataGenerator.Generate(settings.RecordCount, settings.RandomSeed);

        await db.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            var connection = (SqliteConnection)db.Database.GetDbConnection();
            await using var transaction = (SqliteTransaction)await connection.BeginTransactionAsync(cancellationToken);

            if (clearExisting)
            {
                await ExecuteAsync(connection, transaction,
                    """
                    DELETE FROM RequestStatusChanges;
                    DELETE FROM Requests;
                    DELETE FROM sqlite_sequence WHERE name IN ('Requests', 'RequestStatusChanges');
                    """, cancellationToken);
            }

            await using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText =
                """
                INSERT INTO Requests (Title, OrganizationName, Status, Priority, AssignedTo, CreatedAt, UpdatedAt, Version)
                VALUES ($title, $organization, $status, $priority, $assignedTo, $createdAt, $updatedAt, $version);
                """;
            var title = insert.Parameters.Add("$title", SqliteType.Text);
            var organization = insert.Parameters.Add("$organization", SqliteType.Text);
            var status = insert.Parameters.Add("$status", SqliteType.Integer);
            var priority = insert.Parameters.Add("$priority", SqliteType.Integer);
            var assignedTo = insert.Parameters.Add("$assignedTo", SqliteType.Text);
            var createdAt = insert.Parameters.Add("$createdAt", SqliteType.Text);
            var updatedAt = insert.Parameters.Add("$updatedAt", SqliteType.Text);
            var version = insert.Parameters.Add("$version", SqliteType.Integer);

            foreach (var request in requests)
            {
                title.Value = request.Title;
                organization.Value = request.OrganizationName;
                status.Value = (int)request.Status;
                priority.Value = (int)request.Priority;
                assignedTo.Value = (object?)request.AssignedTo ?? DBNull.Value;
                // אותו פורמט שבו EF Core שומר DateTime ב-SQLite.
                createdAt.Value = request.CreatedAt;
                updatedAt.Value = request.UpdatedAt;
                version.Value = request.Version;
                await insert.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }

        logger.LogInformation("Seeded {Count} requests (seed {Seed}) in {ElapsedMs} ms",
            requests.Count, settings.RandomSeed, stopwatch.ElapsedMilliseconds);
    }

    private static async Task ExecuteAsync(
        SqliteConnection connection, SqliteTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
