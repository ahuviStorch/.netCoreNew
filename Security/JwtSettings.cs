namespace SweetBakery.Security;

/// <summary>
/// הגדרות ה-JWT, מחוברות לסעיף <c>Jwt</c> ב-appsettings.json.
/// </summary>
/// <remarks>
/// למה class ולא IOptions&lt;JwtSettings&gt; ישירות? כדי שה-validator יוכל לזרוק
/// שגיאה ברורה בזמן עליית האפליקציה (fail-fast), ולא להפיק טוקנים שלא ניתן לאמת.
///
/// ה-Key **אסור** שיהיה ב-appsettings.json בפרויקט אמיתי. כאן יש placeholder בלבד.
/// הסוד האמיתי יבוא מ:
///   dotnet user-secrets set "Jwt:Key" "&lt;אורך30+תווים&gt;"
/// או ממשתנה סביבה: Jwt__Key.
/// </remarks>
public class JwtSettings
{
    /// <summary>שם הסעיף ב-configuration.</summary>
    public const string SectionName = "Jwt";

    /// <summary>
    /// ערך ה-Key של ה-placeholder ב-appsettings.json. אם ה-Key שווה לזה –
    /// ה-validator של <see cref="ValidateOrThrow"/> יזרוק שגיאה ויעצור את האפליקציה.
    /// </summary>
    public const string PlaceholderKey = "PLACEHOLDER-CHANGE-ME-VIA-USER-SECRETS-OR-ENV-VARIABLE";

    /// <summary>ה-Issuer של הטוקן. מופיע כ-iss, ונבדק בזמן אימות.</summary>
    public string Issuer { get; set; } = "";

    /// <summary>ה-Audience של הטוקן. מופיע כ-aud, ונבדק בזמן אימות.</summary>
    public string Audience { get; set; } = "";

    /// <summary>
    /// המפתח הסודי לחתימת HS256. חייב להיות לפחות 32 בתים (256 ביט) –
    /// אחרת HMAC-SHA256 "מקצר" את המפתח בשקט ובאבטחה יורדת.
    /// </summary>
    public string Key { get; set; } = "";

    /// <summary>תוקף אסימון הגישה בדקות. ברירת מחדל: 15.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>תוקף אסימון הרענון בימים. (בשימוש ב-STEP 5.)</summary>
    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>
    /// בודק שההגדרות תקינות. זורק <see cref="InvalidOperationException"/>
    /// עם הודעה ברורה – כדי שלא נצא לאוויר עם מפתח placeholder או חלש מדי.
    /// </summary>
    public void ValidateOrThrow()
    {
        if (string.IsNullOrWhiteSpace(Issuer))
            throw new InvalidOperationException("Jwt:Issuer חסר או ריק ב-appsettings.");

        if (string.IsNullOrWhiteSpace(Audience))
            throw new InvalidOperationException("Jwt:Audience חסר או ריק ב-appsettings.");

        if (string.IsNullOrWhiteSpace(Key))
            throw new InvalidOperationException("Jwt:Key חסר. הגדר אותו ב-user-secrets או במשתנה סביבה Jwt__Key.");

        // ה-placeholder מה-appsettings.json – חובה להחליף. אחרת טוקנים ניתנים לזיוף
        // על-ידי כל מי שקרא את הקוד ב-git.
        if (string.Equals(Key, PlaceholderKey, StringComparison.Ordinal))
            throw new InvalidOperationException(
                "Jwt:Key הוא עדיין placeholder מה-appsettings.json. " +
                "הגדר סוד אמיתי: dotnet user-secrets set \"Jwt:Key\" \"<30+ תווים>\" " +
                "או משתנה סביבה Jwt__Key.");

        // HMAC-SHA256 עם מפתח קצר מ-256 ביט – חלש (רך). דורשים לפחות 32 בתים.
        // סופרים בתים ולא תווים, כי מחרוזת UTF-8 של תגים עבריים יכולה להיות ארוכה יותר.
        int keyBytes = System.Text.Encoding.UTF8.GetByteCount(Key);
        if (keyBytes < 32)
            throw new InvalidOperationException(
                $"Jwt:Key קצר מדי ({keyBytes} בתים). נדרשים לפחות 32 בתים (256 ביט) עבור HMAC-SHA256.");

        if (AccessTokenMinutes <= 0)
            throw new InvalidOperationException("Jwt:AccessTokenMinutes חייב להיות חיובי.");

        if (RefreshTokenDays <= 0)
            throw new InvalidOperationException("Jwt:RefreshTokenDays חייב להיות חיובי.");
    }
}
