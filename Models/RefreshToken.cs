namespace SweetBakery.Models;

/// <summary>
/// רשומת אסימון רענון (refresh token) לשמירה ב-App_Data/refresh-tokens.json.
/// </summary>
/// <remarks>
/// **מה נשמר בקובץ:** רק hash (SHA-256) של האסימון – לעולם לא האסימון עצמו.
/// הערך הגלוי קיים רק ב-cookie HttpOnly של הדפדפן. אם הקובץ ידלוף – לא ניתן
/// להשתמש ב-hash כדי להתחזות למשתמש (בניגוד לסיסמה, כאן אין צורך ב-PBKDF2:
/// האסימון הוא 64 בתים אקראיים, לא ניחוש אנושי, ולכן SHA-256 מהיר מספיק).
///
/// **למה לא JWT ל-refresh:** אסימון רענון חייב להיות ניתן לביטול מיידי (logout).
/// JWT הוא חסר-מצב (stateless) – אחרי שהונפק אי אפשר "למחוק" אותו. לכן כאן
/// יש רשומה בשרת, ו-bיטול = סימון <see cref="RevokedAtUtc"/>.
///
/// **rotation:** בכל refresh נוצרת רשומה חדשה, והישנה מסומנת כבוטלה עם
/// <see cref="ReplacedByTokenHash"/>. אם מישהו מנסה להשתמש שוב באסימון ישן –
/// הוא נדחה, ואפשר לזהות גניבה.
/// </remarks>
public class RefreshToken
{
    /// <summary>מזהה ייחודי של הרשומה (לא האסימון עצמו).</summary>
    public Guid Id { get; set; }

    /// <summary>SHA-256 (Base64) של האסימון הגלוי. זה מה שמחפשים בו.</summary>
    public string TokenHash { get; set; } = "";

    /// <summary>המשתמש שאליו שייך האסימון (UserId מתוך users.json).</summary>
    public Guid UserId { get; set; }

    /// <summary>זמן יצירת האסימון (UTC).</summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>זמן תפוגה (UTC) – CreatedAtUtc + Jwt:RefreshTokenDays.</summary>
    public DateTime ExpiresAtUtc { get; set; }

    /// <summary>
    /// זמן הביטול (UTC), או null אם האסימון עדיין בתוקף.
    /// מתמלא ב-logout או ב-rotation.
    /// </summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>
    /// ה-hash של האסימון שהחליף את זה (אם בוטל בגלל rotation), או null.
    /// </summary>
    public string? ReplacedByTokenHash { get; set; }
}
