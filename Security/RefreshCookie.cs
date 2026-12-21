namespace SweetBakery.Security;

/// <summary>
/// הגדרות ה-cookie של אסימון הרענון – במקום אחד, כדי ש-login, refresh ו-logout
/// ישתמשו באותם פרמטרים בדיוק (חשוב במיוחד למחיקה: Delete חייב להתאים ל-Set).
/// </summary>
/// <remarks>
/// **HttpOnly:** ה-JS לא יכול לקרוא את ה-cookie – גם אם יש XSS, האסימון לא נגנב.
/// **Secure:** ה-cookie נשלח רק ב-HTTPS (בדפדפנים מודרניים localhost נחשב secure context).
/// **SameSite=Strict:** ה-cookie לא נשלח בבקשות cross-site – הגנה מפני CSRF.
///   לכן אין צורך ב-CSRF double-submit (הוא נדרש רק כשה-SameSite אינו Strict).
/// **Path=/auth:** ה-cookie נשלח רק ל-endpoints תחת /auth – לא לכל האפליקציה.
/// </remarks>
public static class RefreshCookie
{
    /// <summary>שם ה-cookie.</summary>
    public const string Name = "sb_refresh";

    /// <summary>נתיב ה-cookie.</summary>
    public const string Path = "/auth";

    /// <summary>יוצר את אפשרויות ה-cookie להגדרה (login/refresh).</summary>
    public static CookieOptions CreateOptions(DateTime expiresAtUtc)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc)),
            IsEssential = true
        };
    }

    /// <summary>
    /// יוצר את אפשרויות ה-cookie למחיקה (logout / refresh שנכשל).
    /// חייב להתאים ל-<see cref="CreateOptions"/> (אותו Path ו-SameSite),
    /// אחרת הדפדפן לא ימחק את ה-cookie.
    /// </summary>
    public static CookieOptions DeleteOptions()
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = Path,
            Expires = DateTimeOffset.UnixEpoch,
            IsEssential = true
        };
    }
}
