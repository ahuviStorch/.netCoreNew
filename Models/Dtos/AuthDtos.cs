namespace SweetBakery.Models.Dtos;

/// <summary>
/// גוף בקשת הרשמה – מה שהלקוח שולח.
/// </summary>
/// <remarks>
/// שים לב מה **אין** כאן: Role ו-ClearanceLevel. אלה נקבעים על-ידי השרת בלבד.
/// אם לקוח יוסיף אותם ל-JSON – הם יתעלמו בשקט (עקרון deny-by-default).
/// </remarks>
public class RegisterRequest
{
    /// <summary>שם משתמש.</summary>
    public string UserName { get; set; } = "";

    /// <summary>סיסמה גלויה – מגיעה לשרת ב-HTTPS, מאיצ'ה לפני שמירה.</summary>
    public string Password { get; set; } = "";
}

/// <summary>גוף בקשת התחברות.</summary>
public class LoginRequest
{
    /// <summary>שם משתמש.</summary>
    public string UserName { get; set; } = "";

    /// <summary>סיסמה גלויה.</summary>
    public string Password { get; set; } = "";
}

/// <summary>
/// תגובת התחברות/רענון. מכילה רק את האסימון – השרת מניח את ה-refresh
/// כ-cookie HttpOnly בנפרד, לא בגוף התשובה.
/// </summary>
public class AuthResponse
{
    /// <summary>אסימון גישה (JWT) – הלקוח שומר אותו בזיכרון בלבד.</summary>
    public string AccessToken { get; set; } = "";
}

/// <summary>
/// תגובת /auth/me. מכילה רק שדות בטוחים – אין כאן PasswordHash.
/// </summary>
public class UserDto
{
    /// <summary>מזהה משתמש.</summary>
    public Guid Id { get; set; }

    /// <summary>שם משתמש.</summary>
    public string UserName { get; set; } = "";

    /// <summary>תפקיד (מחרוזת קריאה, למשל "admin").</summary>
    public string Role { get; set; } = "";

    /// <summary>רמת הרשאה.</summary>
    public int ClearanceLevel { get; set; }

    /// <summary>זמן יצירת החשבון ב-UTC.</summary>
    public DateTime CreatedAtUtc { get; set; }
}
