using SweetBakery.Models;

namespace SweetBakery.Interfaces;

/// <summary>
/// שירות אסימוני רענון: יצירה, אימות, rotation וביטול.
/// </summary>
/// <remarks>
/// הממשק מפריד בין "מה זה אסימון רענון" (כאן) לבין "איך שולחים אותו ב-HTTP"
/// (cookie ב-<c>AuthController</c>). השירות לא נוגע ב-HttpContext.
///
/// **אף פעם לא לרשום ללוג** את הערך הגלוי של האסימון – הוא סוד.
/// </remarks>
public interface IRefreshTokenService
{
    /// <summary>
    /// יוצר אסימון רענון חדש למשתמש, שומר את ה-hash שלו, ומחזיר את הערך הגלוי
    /// (שיישלח ל-cookie HttpOnly) ואת זמן התפוגה.
    /// </summary>
    Task<(string PlainToken, DateTime ExpiresAtUtc)> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// מאמת אסימון רענון גלוי ומבצע rotation: מבטל את הישן ומנפיק חדש לאותו משתמש.
    /// </summary>
    /// <returns>
    /// תוצאת ה-rotation: המשתמש (אם נמצא והוא פעיל), האסימון החדש וזמן התפוגה,
    /// או <c>null</c> אם האסימון לא קיים / פג / בוטל / המשתמש לא פעיל.
    /// </returns>
    Task<RefreshRotationResult?> RotateAsync(
        string plainToken,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// מבטל אסימון רענון גלוי (logout). אם האסימון לא קיים – לא קורה כלום.
    /// </summary>
    /// <returns><c>true</c> אם נמצא אסימון פעיל ובוטל; אחרת <c>false</c>.</returns>
    Task<bool> RevokeAsync(string plainToken, CancellationToken cancellationToken = default);

    /// <summary>מבטל את כל האסימונים הפעילים של משתמש.</summary>
    Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// תוצאת rotation מוצלחת: המשתמש, האסימון הגלוי החדש וזמן התפוגה.
/// </summary>
public sealed class RefreshRotationResult
{
    /// <summary>המשתמש שאליו שייך האסימון (נטען מחדש מה-repository).</summary>
    public required User User { get; init; }

    /// <summary>האסימון הגלוי החדש – יישלח ל-cookie HttpOnly.</summary>
    public required string PlainToken { get; init; }

    /// <summary>זמן התפוגה של האסימון החדש (UTC).</summary>
    public required DateTime ExpiresAtUtc { get; init; }
}
