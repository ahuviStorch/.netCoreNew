using SweetBakery.Interfaces;

namespace SweetBakery.Extensions;

/// <summary>
/// פעולות על האפליקציה (WebApplication) בזמן עלייה – בלי להעמיס על Program.cs.
/// </summary>
public static class WebApplicationExtensions
{
    /// <summary>
    /// מפעיל את ה-seed של משתמשים. אידמפוטנטי: אם יש כבר משתמשים – לא עושה כלום.
    /// </summary>
    /// <remarks>
    /// מדפיס לטרמינל את שמות המשתמשים והסיסמאות הגלויות **רק כאשר נוצרו בפועל**
    /// (הרצה ראשונה, או קובץ ריק). זה נועד לבדיקה מקומית בלבד.
    /// בסביבת production האמיתי – יש להחליף את מנגנון ה-seed ולהסיר את ההדפסה.
    /// </remarks>
    public static async Task SeedUsersAsync(this WebApplication app)
    {
        // Scope מפורש כי ה-seed מושך שירותים (repository) – גם אם הם Singleton,
        // שימוש ב-scope הוא ההרגל הנכון שמאפשר להחליף אותם בעתיד ל-Scoped.
        using var scope = app.Services.CreateScope();

        // קטגוריית לוג ייעודית (לא Microsoft.*) – אחרת ה-"Microsoft.AspNetCore": "Warning"
        // ב-appsettings מחשיך את ההדפסה של ה-seed בערוץ ה-Console.
        var logger = scope.ServiceProvider
            .GetRequiredService<ILoggerFactory>()
            .CreateLogger("SweetBakery.Seed");

        var users = scope.ServiceProvider.GetRequiredService<IUsersRepository>();

        try
        {
            var created = await users.SeedIfEmptyAsync();

            if (created.Count == 0)
            {
                return;
            }

            // הדפסה בעברית, ובפורמט ברור כדי שאפשר יהיה להעתיק משם לבדיקה.
            // הלוג עובר דרך ILogger ולא Console.WriteLine – כך אפשר לכבות/לסנן.
            logger.LogInformation("──────────────────────────────────────────────");
            logger.LogInformation("נוצרו משתמשי ברירת המחדל (הרצה ראשונה בלבד):");
            foreach (var (userName, plainPassword) in created)
            {
                logger.LogInformation("  שם משתמש: {UserName}   סיסמה: {Password}",
                    userName, plainPassword);
            }
            logger.LogInformation("⚠️  אלו סיסמאות בדיקה – החלף אותן לפני production.");
            logger.LogInformation("──────────────────────────────────────────────");
        }
        catch (Exception ex)
        {
            // אם ה-seed נכשל, עדיף להפיל את האפליקציה מלהריץ בלי משתמשים
            // (כי אז אי-אפשר להתחבר בכלל, וזו טעות שקטה וקשה לאיתור).
            logger.LogError(ex, "נכשל ה-seed של משתמשים – האפליקציה מופסקת.");
            throw;
        }
    }
}
