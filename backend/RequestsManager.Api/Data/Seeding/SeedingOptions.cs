namespace RequestsManager.Api.Data.Seeding;

public sealed class SeedingOptions
{
    public const string SectionName = "Seeding";

    /// <summary>האם ליצור נתוני בדיקה כאשר הטבלה ריקה.</summary>
    public bool Enabled { get; set; } = true;

    public int RecordCount { get; set; } = 100_000;

    /// <summary>Seed קבוע ⇒ אותם נתונים בדיוק בכל יצירה מחדש (חשוב להשוואת מדידות ביצועים).</summary>
    public int RandomSeed { get; set; } = 20261201;
}
