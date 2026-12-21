using System.Text.Json;
using System.Text.Json.Serialization;

namespace SweetBakery.Data;

/// <summary>
/// נקודת אמת אחת (single source of truth) להגדרות System.Text.Json של שכבת האחסון.
/// הסיבה לקיום: שמירה וקריאה של אותם קבצים חייבות להשתמש באותן הגדרות,
/// אחרת קובץ שנכתב ב-camelCase יכול להיקרא כאילו השדות חסרים (case-sensitive).
/// </summary>
public static class JsonDefaults
{
    /// <summary>
    /// ההגדרות הראשיות לשימוש בכל קריאה/כתיבה של JSON בפרויקט.
    /// </summary>
    /// <remarks>
    /// - <c>WriteIndented</c>: כדי שאפשר יהיה לפתוח את הקבצים ב-App_Data ולבדוק בעין.
    /// - <c>PropertyNamingPolicy = CamelCase</c>: סטנדרט מוכר גם ל-JS בצד הלקוח (STEP 1).
    /// - <c>JsonStringEnumConverter</c>: ערכי enum נשמרים כמחרוזות קריאות ולא כמספרים,
    ///   כדי ששינוי סדר enum בעתיד לא "ישנה" את המשמעות של נתונים קיימים.
    /// </remarks>
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };
}
