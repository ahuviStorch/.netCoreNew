namespace SweetBakery.Models;

/// <summary>
/// מודל משתמש לשמירה ב-App_Data/users.json.
/// </summary>
/// <remarks>
/// שים לב: <see cref="PasswordHash"/> הוא hash בלבד – אין שדה סיסמה בטקסט גלוי.
/// המחלקה אינה יוצאת לשום תגובת API כמו שהיא – תמיד ממופה ל-UserDto ללא hash.
/// </remarks>
public class User
{
    /// <summary>מזהה ייחודי של המשתמש. נוצר על-ידי השרת.</summary>
    public Guid Id { get; set; }

    /// <summary>שם משתמש (ייחודי, השוואה case-insensitive ברמת ה-repository).</summary>
    public string UserName { get; set; } = "";

    /// <summary>
    /// hash של הסיסמה בפורמט PBKDF2 (ראה PasswordHasher). לעולם לא מוחזר ב-JSON
    /// של לקוח. שדה זה נשמר בקובץ בלבד.
    /// </summary>
    public string PasswordHash { get; set; } = "";

    /// <summary>תפקיד המשתמש – קובע את ה-policies שהוא עובר.</summary>
    public UserRole Role { get; set; } = UserRole.User;

    /// <summary>
    /// רמת הרשאה (clearance). נקבעת על-ידי השרת בלבד.
    /// הערכים בשימוש: 1 ו-2 (ראה policy ClearanceLevel1/2 ב-STEP 3).
    /// </summary>
    public int ClearanceLevel { get; set; } = 1;

    /// <summary>
    /// זמן יצירת המשתמש. תמיד UTC – כי המרות אזור-זמן בשרת יוצרות באגים קשים.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// האם המשתמש פעיל. משתמש לא-פעיל לא יכול להתחבר גם עם סיסמה נכונה.
    /// </summary>
    public bool IsActive { get; set; } = true;
}
