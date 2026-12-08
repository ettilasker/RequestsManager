using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using RequestsManager.Api.Caching;
using RequestsManager.Api.Data;
using RequestsManager.Api.Data.Seeding;
using RequestsManager.Api.Infrastructure;
using RequestsManager.Api.Services;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers(options =>
    {
        // ה-Validation מוגדר במפורש ([Required]) על ה-DTOs. בלי ההגדרה הזו, גוף JSON לא תקין
        // מייצר גם שגיאת "The body field is required" מבלבלת לצד השגיאה האמיתית.
        options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .AddJsonOptions(options =>
    {
        // Enums מוחזרים ומתקבלים כשמות ("InProgress") ולא כמספרים: חוזה קריא ויציב.
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
        // לא לחשוף ללקוח הודעות פנימיות של ה-Deserializer (שמות טיפוסים .NET).
        // השגיאה עדיין מצביעה על השדה הבעייתי (למשל "$.newStatus").
        options.AllowInputFormatterExceptionMessages = false;
    });

builder.Services.AddOpenApi();

// טיפול גלובלי בשגיאות: כל תשובת שגיאה היא ProblemDetails (RFC 9457) עם traceId.
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// DbContext = Scoped (ברירת המחדל): מופע אחד לכל בקשת HTTP.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(DatabaseSetup.BuildConnectionString(builder.Configuration, builder.Environment)));

builder.Services.Configure<SeedingOptions>(builder.Configuration.GetSection(SeedingOptions.SectionName));
builder.Services.AddScoped<DataSeeder>();

// TimeProvider מוזרק (ולא DateTime.UtcNow) כדי שאפשר יהיה לשלוט בזמן בבדיקות.
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddMemoryCache();
builder.Services.AddSingleton<SummaryCache>();
builder.Services.AddScoped<RequestQueryService>();
builder.Services.AddScoped<RequestStatusService>();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(); // תיעוד API אינטראקטיבי: /scalar
}

app.MapControllers();

await app.InitializeDatabaseAsync(reseed: args.Contains("--reseed"));

await app.RunAsync();

// מאפשר ל-WebApplicationFactory בבדיקות ה-Integration לגשת ל-Program.
public partial class Program;
