using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<ServiceRequest> Requests => Set<ServiceRequest>();

    public DbSet<RequestStatusChange> StatusChanges => Set<RequestStatusChange>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // ב-SQLite אין טיפוס תאריך: התאריכים נשמרים כטקסט ISO-8601 ("yyyy-MM-dd HH:mm:ss"),
        // שממוין נכון גם כטקסט, ולכן השוואות טווח ואינדקסים עובדים כרגיל.
        // כל הזמנים במערכת הם UTC; הממיר מחזיר DateTimeKind.Utc בקריאה.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ServiceRequest>(entity =>
        {
            entity.ToTable("Requests");
            entity.HasKey(r => r.Id);

            entity.Property(r => r.Title).HasMaxLength(200).IsRequired();
            entity.Property(r => r.OrganizationName).HasMaxLength(200).IsRequired();
            entity.Property(r => r.AssignedTo).HasMaxLength(100);

            // EF מוסיף את Version ל-WHERE של כל UPDATE; אם אף שורה לא עודכנה,
            // נזרק DbUpdateConcurrencyException. זו אכיפת ה-Optimistic Concurrency ברמת ה-DB.
            entity.Property(r => r.Version).IsConcurrencyToken();

            // אינדקסים לתרחישי השליפה המרכזיים; נבחרו לפי מדידה (docs/PERFORMANCE.md).
            // ב-SQLite כל אינדקס כולל במובלע את ה-rowid (= Id), ולכן אינדקס על CreatedAt
            // תומך במלואו במיון "CreatedAt DESC, Id DESC" (כולל המפתח המשני).

            // מיון ברירת המחדל (החדשות קודם) וטווח תאריכים: העמוד נקרא ישירות מהאינדקס, בלי מיון.
            entity.HasIndex(r => r.CreatedAt);

            // סינון סטטוס/עדיפות + ספירה, ו-GROUP BY של הנתונים המסכמים: מכוסה כולו ע"י האינדקס (Covering).
            entity.HasIndex(r => new { r.Status, r.Priority, r.CreatedAt });

            // "הפניות של מטפל X בטווח תאריכים": שוויון על המטפל, ואז טווח ומיון על התאריך – הכול באינדקס.
            entity.HasIndex(r => new { r.AssignedTo, r.CreatedAt });

            // סינון לפי ארגון (864 ערכים – סלקטיבי מאוד), מיון לפי שם ארגון ו-DISTINCT לרשימת הבחירה.
            entity.HasIndex(r => r.OrganizationName);
        });

        modelBuilder.Entity<RequestStatusChange>(entity =>
        {
            entity.ToTable("RequestStatusChanges");
            entity.HasKey(c => c.Id);

            entity.Property(c => c.ChangedBy).HasMaxLength(100).IsRequired();

            // היסטוריה אינה נמחקת יחד עם הפנייה (Audit).
            entity.HasOne<ServiceRequest>()
                .WithMany()
                .HasForeignKey(c => c.RequestId)
                .OnDelete(DeleteBehavior.Restrict);

            // שליפת היסטוריה של פנייה אחת, ממוינת לפי זמן.
            entity.HasIndex(c => new { c.RequestId, c.ChangedAt });
        });
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
