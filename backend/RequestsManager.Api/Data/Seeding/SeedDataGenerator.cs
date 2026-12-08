using RequestsManager.Api.Domain;

namespace RequestsManager.Api.Data.Seeding;

/// <summary>
/// מייצר פניות בדיקה באופן דטרמיניסטי: אותו Seed ⇒ אותם נתונים.
/// כל הנתונים בדויים.
/// </summary>
public static class SeedDataGenerator
{
    /// <summary>תאריך עוגן קבוע (ולא "עכשיו"), כדי שהנתונים יהיו זהים בכל הרצה.</summary>
    public static readonly DateTime AnchorDateUtc = new(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

    private const int SecondsPerDay = 24 * 3600;
    private const int HistoryDays = 730;
    private const int MaxUpdateDelayDays = 60;

    private static readonly string[] TitleSubjects =
    [
        "בקשה לעדכון פרטי מעסיק", "בירור בנושא דיווח שכר חודשי", "בקשה לאישור העסקת עובדים",
        "בקשה להחזר תשלום עודף", "בקשה לפריסת חוב לתשלומים", "עדכון כתובת הארגון",
        "עדכון פרטי איש קשר", "בקשה להנפקת אישור ניכוי", "תלונה על עיכוב בטיפול",
        "דיווח על תקלה בממשק המקוון", "ערעור על החלטה", "בקשה לקבלת נתונים סטטיסטיים",
        "השלמת מסמכים לבקשה קודמת", "בירור סטטוס של בקשה קודמת", "בקשה לביטול רישום",
        "רישום ארגון חדש", "עדכון מספר עובדים", "בקשה להארכת מועד הגשה",
        "פנייה בנושא דוח שנתי", "שאלה בנושא זכאות להטבה", "בקשה לשינוי סיווג ענף",
        "דיווח על שינוי בעלות", "בקשה לקבלת העתק מסמך", "בירור חיוב כפול",
        "בקשה לעדכון פרטי חשבון בנק"
    ];

    private static readonly string[] TitleQualifiers =
    [
        "", "", "", "- דחוף", "- רבעון 1", "- רבעון 2", "- רבעון 3", "- רבעון 4",
        "- שנת 2025", "- שנת 2026", "- סניף מרכז", "- סניף צפון", "- סניף דרום"
    ];

    private static readonly string[] OrganizationPrefixes =
    [
        "אלון", "ארז", "אופק", "גליל", "גלובל", "דקל", "הדר", "זוהר", "חרמון", "יהלום", "כרמל", "לביא",
        "מגדל", "נגב", "סלע", "עמק", "פסגה", "צפון", "קשת", "רימון", "שקד", "תבור", "אורות", "ים"
    ];

    private static readonly string[] OrganizationTypes =
    [
        "תעשיות", "שירותים", "מערכות", "לוגיסטיקה", "מזון", "בנייה",
        "טכנולוגיות", "סחר", "ייעוץ", "אחזקות", "תקשורת", "אנרגיה"
    ];

    private static readonly string[] OrganizationSuffixes = ["בע\"מ", "ושות' בע\"מ", "אגודה שיתופית"];

    private static readonly string[] Handlers =
    [
        "דנה כהן", "יוסי לוי", "מיכל מזרחי", "אבי פרץ", "רונית ביטון", "משה אברהם", "נועה פרידמן",
        "עומר שפירו", "שירה כץ", "איתי גולן", "טל אוחיון", "יעל דהן", "אורי רוזן", "הילה בן דוד",
        "גיל אשכנזי", "מאיה סגל", "רועי חדד", "ליאת וקנין", "עידו קפלן", "ענבל שלום"
    ];

    /// <summary>כל צירופי שמות הארגונים (24 × 12 × 3 = 864 ארגונים).</summary>
    public static IReadOnlyList<string> OrganizationNames { get; } =
    [
        .. from prefix in OrganizationPrefixes
           from type in OrganizationTypes
           from suffix in OrganizationSuffixes
           select $"{prefix} {type} {suffix}"
    ];

    public static IReadOnlyList<string> HandlerNames => Handlers;

    /// <summary>מחזיר את הפניות ממוינות לפי CreatedAt, כך שה-Id עולה יחד עם זמן היצירה.</summary>
    public static List<ServiceRequest> Generate(int count, int seed)
    {
        // Random עם Seed מפורש משתמש באלגוריתם יציב בין גרסאות .NET.
        var random = new Random(seed);
        var requests = new List<ServiceRequest>(count);

        for (var i = 0; i < count; i++)
        {
            var ageSeconds = random.Next(0, HistoryDays * SecondsPerDay);
            var createdAt = AnchorDateUtc.AddSeconds(-ageSeconds);
            var status = PickStatus(random, ageDays: (double)ageSeconds / SecondsPerDay);

            // העדכון האחרון: בין יום היצירה ל-60 יום אחריו, ולא אחרי תאריך העוגן.
            var maxUpdateDelaySeconds = Math.Min(ageSeconds, MaxUpdateDelayDays * SecondsPerDay);
            var updatedAt = status == RequestStatus.New || maxUpdateDelaySeconds == 0
                ? createdAt
                : createdAt.AddSeconds(random.Next(0, maxUpdateDelaySeconds));

            var qualifier = TitleQualifiers[random.Next(TitleQualifiers.Length)];
            var title = $"{TitleSubjects[random.Next(TitleSubjects.Length)]} {qualifier}".Trim();

            requests.Add(new ServiceRequest
            {
                Title = title,
                OrganizationName = OrganizationNames[random.Next(OrganizationNames.Count)],
                Status = status,
                Priority = PickPriority(random),
                // פנייה חדשה עשויה עדיין להיות ללא מטפל; כל השאר משובצות.
                AssignedTo = status == RequestStatus.New && random.Next(100) < 60
                    ? null
                    : Handlers[random.Next(Handlers.Length)],
                CreatedAt = createdAt,
                UpdatedAt = updatedAt,
                Version = 1
            });
        }

        requests.Sort((a, b) => a.CreatedAt.CompareTo(b.CreatedAt));
        return requests;
    }

    private static RequestStatus PickStatus(Random random, double ageDays)
    {
        var roll = random.Next(100);

        // פניות מהשבוע האחרון עדיין לא הסתיימו; פניות ישנות ברובן הושלמו.
        if (ageDays < 7)
        {
            return roll switch
            {
                < 50 => RequestStatus.New,
                < 80 => RequestStatus.InProgress,
                _ => RequestStatus.Waiting
            };
        }

        return roll switch
        {
            < 10 => RequestStatus.New,
            < 30 => RequestStatus.InProgress,
            < 45 => RequestStatus.Waiting,
            _ => RequestStatus.Completed
        };
    }

    private static RequestPriority PickPriority(Random random) => random.Next(100) switch
    {
        < 40 => RequestPriority.Low,
        < 80 => RequestPriority.Medium,
        _ => RequestPriority.High
    };
}
