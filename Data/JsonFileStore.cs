using System.Text.Json;
using SweetBakery.Interfaces;

namespace SweetBakery.Data;

/// <summary>
/// מימוש <see cref="IJsonFileStore{T}"/> על גבי קובץ JSON יחיד בדיסק.
/// </summary>
/// <typeparam name="T">סוג הפריט ברשימה.</typeparam>
/// <remarks>
/// למה Singleton: הקובץ אחד, והנעילה (<see cref="SemaphoreSlim"/>) חייבת להיות משותפת
/// לכל הבקשות. אם היינו רושמים אותו Scoped – כל בקשה הייתה מקבלת Semaphore אחר
/// וההגנה מפני interleaving הייתה מתבטלת.
///
/// איפה הקובץ: ContentRoot/App_Data – מחוץ ל-wwwroot, ולכן לא נגיש כ-static file.
///
/// למה כתיבה אטומית: כתיבה ישירה על הקובץ ("File.WriteAllText") יכולה להיקטע
/// באמצע (crash, כיבוי) ולהשאיר קובץ חצי כתוב – כלומר איבוד כל המשתמשים.
/// הפתרון: כותבים לקובץ זמני באותה תיקייה, ואז File.Replace/File.Move על הקובץ האמיתי.
/// ה-move בתוך אותה תיקייה הוא פעולה אטומית ברמת NTFS.
///
/// למה קריאה לא נועלת: קריאה של קובץ שלא משתנה בזמן קריאה היא בטוחה מטיבה,
/// וה"אטומיות" של ה-move מבטיחה שהקורא רואה או את הקובץ הישן או את החדש – לא חצי.
/// </remarks>
public sealed class JsonFileStore<T> : IJsonFileStore<T> where T : class
{
    private readonly string _filePath;
    private readonly SemaphoreSlim _writeLock = new(1, 1);
    private readonly ILogger<JsonFileStore<T>> _logger;

    /// <summary>
    /// יוצר store עבור קובץ בשם <paramref name="fileName"/> בתיקיית האחסון שמוגדרת ב-Configuration.
    /// </summary>
    public JsonFileStore(
        IConfiguration configuration,
        IWebHostEnvironment env,
        ILogger<JsonFileStore<T>> logger,
        string fileName)
    {
        _logger = logger;

        // נתיב האחסון מגיע מקונפיגורציה ("Storage:DataFolder") כדי שאפשר יהיה
        // להזיז אותו בלי לגעת בקוד (למשל לסביבת בדיקות). ברירת המחדל: App_Data.
        string folder = configuration["Storage:DataFolder"] ?? "App_Data";
        string absoluteFolder = Path.IsPathRooted(folder)
            ? folder
            : Path.Combine(env.ContentRootPath, folder);

        // יצירת התיקייה היא idempotent – אם היא קיימת לא קורה כלום.
        Directory.CreateDirectory(absoluteFolder);

        _filePath = Path.Combine(absoluteFolder, fileName);
    }

    /// <summary>הנתיב המוחלט של הקובץ (בעיקר לדיבוג ולבדיקות).</summary>
    public string FilePath => _filePath;

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> ReadAllAsync(CancellationToken cancellationToken = default)
    {
        // אין קובץ – זו מצב תקין בקריאה הראשונה. מחזירים רשימה ריקה
        // וה-seed/לוגיקה מעל תשמור את הקובץ בפועל.
        if (!File.Exists(_filePath))
        {
            return Array.Empty<T>();
        }

        await using var stream = new FileStream(
            _filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            useAsync: true);

        // DeserializeAsync קורא ישירות מהסטרים – לא צוברים מחרוזת ענקית בזיכרון.
        var list = await JsonSerializer.DeserializeAsync<List<T>>(
            stream, JsonDefaults.Options, cancellationToken);

        return list ?? new List<T>();
    }

    /// <inheritdoc />
    public async Task WriteAllAsync(
        IEnumerable<T> items,
        CancellationToken cancellationToken = default)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            await WriteUnlockedAsync(items, cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<T>> UpdateAsync(
        Func<IReadOnlyList<T>, IEnumerable<T>> update,
        CancellationToken cancellationToken = default)
    {
        // הקריאה AND הכתיבה תחת אותה נעילה – זה מה שמונע "lost update":
        // שתי בקשות קוראות את הרשימה הישנה, ושתיהן כותבות, אחת דורסת את השנייה.
        // כאן הבקשה השנייה תקרא את התוצאה של הראשונה.
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            var current = await ReadAllAsync(cancellationToken);
            var updated = update(current).ToList();
            await WriteUnlockedAsync(updated, cancellationToken);
            return updated;
        }
        finally
        {
            _writeLock.Release();
        }
    }

    /// <summary>
    /// מבצע את הכתיבה עצמה – מניח שהקורא כבר מחזיק בנעילה <see cref="_writeLock"/>.
    /// </summary>
    private async Task WriteUnlockedAsync(
        IEnumerable<T> items,
        CancellationToken cancellationToken)
    {
        // קובץ זמני באותה תיקייה – חייב להיות באותה תיקייה כדי ש-File.Move
        // יהיה החלפה אטומית ולא העברה בין כרכים (שלא אטומית).
        string tempPath = _filePath + ".tmp";

        await using (var stream = new FileStream(
            tempPath,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            bufferSize: 4096,
            useAsync: true))
        {
            await JsonSerializer.SerializeAsync(
                stream, items, JsonDefaults.Options, cancellationToken);

            // FlushAsync מבטיח שהנתונים נמצאים בדיסק (לא רק ב-OS buffer)
            // לפני ה-Move – אחרת גם אחרי ה-Move אפשר לאבד אותם בכיבוי.
            await stream.FlushAsync(cancellationToken);
        }

        // replace=true: אם הקובץ כבר קיים – מחליפים אותו אטומית.
        // אם אין קובץ קיים (הרצה ראשונה) – File.Replace זורק, ולכן File.Move.
        if (File.Exists(_filePath))
        {
            try
            {
                File.Replace(tempPath, _filePath, destinationBackupFileName: null);
                return;
            }
            catch (Exception ex)
            {
                // אם File.Replace נכשל (למשל התנגשות עם antivirus / סינון),
                // נופלים אחורה ל-Move עם overwrite. עדיין בטוח יותר מכתיבה ישירה.
                _logger.LogWarning(ex,
                    "File.Replace failed for {Path}, falling back to File.Move", _filePath);
            }
        }

        File.Move(tempPath, _filePath, overwrite: true);
    }
}
