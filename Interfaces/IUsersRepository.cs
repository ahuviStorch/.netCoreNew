using SweetBakery.Models;

namespace SweetBakery.Interfaces;

/// <summary>
/// שכבת גישה למשתמשים מעל ה-JSON store (App_Data/users.json).
/// </summary>
/// <remarks>
/// ה-repository לא מחליט מי רשאי להירשם, איזה role שמים, או איזו רמת הרשאה –
/// אלה החלטות שרת (ראה AuthController ב-STEP 6/7). כאן רק אחסון וקריאה.
/// </remarks>
public interface IUsersRepository
{
    /// <summary>מחזיר משתמש לפי שם (case-insensitive), או null.</summary>
    Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken = default);

    /// <summary>מחזיר משתמש לפי Id, או null.</summary>
    Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// מוסיף משתמש חדש. אם שם המשתמש כבר קיים – זורק <see cref="InvalidOperationException"/>
    /// (כי הייחודיות נבדקת תחת נעילה, אי אפשר פשוט "לקוות").
    /// </summary>
    Task<User> AddAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>
    /// מעדכן משתמש קיים לפי Id. מחזיר <c>true</c> אם נמצא ועודכן.
    /// </summary>
    Task<bool> UpdateAsync(User user, CancellationToken cancellationToken = default);

    /// <summary>
    /// יוצר משתמשי seed ראשוניים רק אם הקובץ ריק.
    /// </summary>
    /// <returns>רשימת (שם משתמש, סיסמה גלויה) של משתמשים שנוצרו כעת; ריקה אם לא נוצרו.</returns>
    /// <remarks>
    /// ההחזרה של הסיסמה הגלויה מוגבלת מראש לזרימת ה-seed בצורה חד-פעמית:
    /// רק ה-caller (Program.cs בהרצה הראשונה) רואה אותה ומדפיס אותה פעם אחת לטרמינל.
    /// אף פעם לא נשמרת בקובץ ואינה מגיעה ל-API.
    /// </remarks>
    Task<IReadOnlyList<(string UserName, string PlainPassword)>> SeedIfEmptyAsync(
        CancellationToken cancellationToken = default);
}
