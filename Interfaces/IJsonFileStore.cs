namespace SweetBakery.Interfaces;

/// <summary>
/// ממשק אחסון גנרי לקובץ JSON יחיד המכיל רשימה של אובייקטים מסוג <typeparamref name="T"/>.
/// </summary>
/// <typeparam name="T">סוג הפריט ברשימה (למשל User, RefreshToken, Product).</typeparam>
/// <remarks>
/// הממשק קיים כדי ש-repositories שונים (Users, RefreshTokens, Products) לא יידעו
/// איך נשמר הקובץ בפועל – כתיבה אטומית, נעילה, מיקום. הם רק מבקשים "תן לי רשימה"
/// או "שמור רשימה". זה מאפשר גם להחליף בעתיד ל-SQL בלי לגעת ב-repositories.
/// </remarks>
public interface IJsonFileStore<T> where T : class
{
    /// <summary>
    /// קורא את כל הפריטים מהקובץ. אם הקובץ לא קיים – מחזיר רשימה ריקה.
    /// </summary>
    /// <returns>רשימה של פריטים (או ריקה אם אין קובץ / קובץ ריק).</returns>
    Task<IReadOnlyList<T>> ReadAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// מחליף את כל תוכן הקובץ ברשימה שסופקה, בצורה אטומית ובנעילה.
    /// </summary>
    /// <param name="items">הרשימה המלאה החדשה.</param>
    /// <param name="cancellationToken">טוקן ביטול.</param>
    Task WriteAllAsync(IEnumerable<T> items, CancellationToken cancellationToken = default);

    /// <summary>
    /// קורא-משנה-כותב תחת נעילה אחת. הבטיחות הזו קריטית כשכמה בקשות HTTP
    /// מנסות להוסיף משתמש במקביל – בלי זה, אחת מהן תדרוס את השנייה.
    /// </summary>
    /// <param name="update">פונקציה המקבלת את הרשימה ומחזירה רשימה חדשה לשמירה.</param>
    /// <param name="cancellationToken">טוקן ביטול.</param>
    Task<IReadOnlyList<T>> UpdateAsync(
        Func<IReadOnlyList<T>, IEnumerable<T>> update,
        CancellationToken cancellationToken = default);
}
