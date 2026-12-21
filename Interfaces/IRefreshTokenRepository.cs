using SweetBakery.Models;

namespace SweetBakery.Interfaces;

/// <summary>
/// שכבת גישה לאסימוני רענון מעל ה-JSON store (App_Data/refresh-tokens.json).
/// </summary>
/// <remarks>
/// כל הפעולות מקבלות/מחזירות <b>hash</b> של האסימון – לא את הערך הגלוי.
/// הערך הגלוי נוצר ונשלח ל-cookie רק ב-<see cref="IRefreshTokenService"/>.
/// </remarks>
public interface IRefreshTokenRepository
{
    /// <summary>מוסיף רשומת אסימון חדשה.</summary>
    Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default);

    /// <summary>מחזיר רשומה לפי hash של האסימון, או null.</summary>
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// מסמן אסימון כבוטל (אם הוא קיים ועדיין לא בוטל).
    /// </summary>
    /// <param name="tokenHash">ה-hash של האסימון לביטול.</param>
    /// <param name="revokedAtUtc">זמן הביטול (UTC).</param>
    /// <param name="replacedByTokenHash">ה-hash של האסימון המחליף (ב-rotation), או null.</param>
    /// <returns><c>true</c> אם נמצא אסימון פעיל ובוטל; אחרת <c>false</c>.</returns>
    Task<bool> RevokeAsync(
        string tokenHash,
        DateTime revokedAtUtc,
        string? replacedByTokenHash = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// מבטל את כל האסימונים הפעילים של משתמש (למשל אם המשתמש הושבת).
    /// </summary>
    /// <returns>מספר האסימונים שבוטלו.</returns>
    Task<int> RevokeAllForUserAsync(
        Guid userId,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken = default);
}
