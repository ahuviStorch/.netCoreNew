namespace SweetBakery.Security;

/// <summary>
/// שמות הפוליסות, התביעות והתפקידים – במקום אחד, בלי "מחרוזות קסם"
/// שמתפזרות בין הקונטרולרים, ה-DI וה-Program.cs.
/// </summary>
/// <remarks>
/// הכל כאן הוא <c>const</c>: שגיאת כתיב תשתקף בזמן קומפילציה, לא בזמן ריצה.
/// </remarks>
public static class AppPolicies
{
    // ---- שמות הפוליסות (כפי שמשתמשים ב-[Authorize(Policy = ...)]) ----

    /// <summary>גישה למנהלים בלבד.</summary>
    public const string Admin = "Admin";

    /// <summary>גישה לסוכנים ולמנהלים (מנהל עובר גם פוליסת Agent).</summary>
    public const string Agent = "Agent";

    /// <summary>רמת הרשאה 1 לפחות (כל משתמש מחובר פעיל).</summary>
    public const string ClearanceLevel1 = "ClearanceLevel1";

    /// <summary>רמת הרשאה 2 ומעלה (סוכן/מנהל לפי ה-seed).</summary>
    public const string ClearanceLevel2 = "ClearanceLevel2";

    // ---- שמות תביעות (claims) בטוקן ----

    /// <summary>שם התביעה של התפקיד. הערך הוא שם ה-enum באותיות קטנות.</summary>
    public const string RoleClaim = "role";

    /// <summary>שם התביעה של רמת ההרשאה. הערך הוא מספר שלם כמחרוזת.</summary>
    public const string ClearanceClaim = "clearance_level";

    // ---- ערכי התפקיד באותיות קטנות (תואמים ל-TokenService) ----

    /// <summary>ערך התפקיד "admin".</summary>
    public const string AdminRole = "admin";

    /// <summary>ערך התפקיד "agent".</summary>
    public const string AgentRole = "agent";

    /// <summary>ערך התפקיד "user".</summary>
    public const string UserRole = "user";
}
