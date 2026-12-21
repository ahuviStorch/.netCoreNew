using SweetBakery.Data;
using SweetBakery.Interfaces;
using SweetBakery.Models;
using SweetBakery.Security;
using SweetBakery.Services;

namespace SweetBakery.Extensions;

/// <summary>
/// רישום כל השירותים של האפליקציה ב-DI – בצורה אחת, במקום אחד,
/// כך ש-Program.cs נשאר קריא (Top-Level Statements) ולא הופך לקובץ ענק.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// מוסיף את כל השירותים של האפליקציה: controllers, services, storage ו-repositories.
    /// </summary>
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddControllers();

        // ---- הגדרות JWT + שירות טוקנים ----
        // קישור ישיר (לא IOptionsMonitor) כדי שנוכל להריץ ValidateOrThrow מיד
        // ולהפיל את האפליקציה עם שגיאה ברורה אם ה-Key הוא עדיין placeholder.
        var jwtSettings = configuration
            .GetSection(JwtSettings.SectionName)
            .Get<JwtSettings>();

        if (jwtSettings is null)
            throw new InvalidOperationException("סעיף Jwt חסר ב-appsettings.json.");

        jwtSettings.ValidateOrThrow();

        // רישום ה-IOptions (לטוקן) וגם instance מוכן לשימוש מיד.
        services.Configure<JwtSettings>(configuration.GetSection(JwtSettings.SectionName));
        services.AddSingleton(jwtSettings);

        services.AddSingleton<ITokenService, TokenService>();

        // שירות אסימוני הרענון (STEP 5) – יצירה, rotation וביטול.
        services.AddSingleton<IRefreshTokenService, RefreshTokenService>();

        // ---- אימות והרשאה (STEP 3) ----
        // מגדיר Bearer/JWT ופוליסות: Admin, Agent, ClearanceLevel1, ClearanceLevel2.
        services.AddJwtAuthentication(jwtSettings);

        // שירות העסקי של מוצרים – Scoped כי הוא קל-משקל ונטול state בין בקשות.
        services.AddScoped<IProductService, ProductService>();

        // ---- שכבת אחסון JSON ----
        // Factory קטן לכל סוג: IJsonFileStore<T> הוא generic, ואין addSingleton עבור
        // generic פתוח – לכן רושמים סגירה מפורשת לכל טיפוס עם שם קובץ שונה.
        // הסיבה ל-Singleton: הנעילה בתוך ה-store חייבת להיות משותפת לכל הבקשות.
        services.AddSingleton<IJsonFileStore<User>>(sp =>
            new JsonFileStore<User>(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<IWebHostEnvironment>(),
                sp.GetRequiredService<ILogger<JsonFileStore<User>>>(),
                fileName: "users.json"));

        services.AddSingleton<IUsersRepository, UsersRepository>();

        // אסימוני רענון – קובץ נפרד, אותו store גנרי עם נעילה ואטומיות.
        services.AddSingleton<IJsonFileStore<RefreshToken>>(sp =>
            new JsonFileStore<RefreshToken>(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<IWebHostEnvironment>(),
                sp.GetRequiredService<ILogger<JsonFileStore<RefreshToken>>>(),
                fileName: "refresh-tokens.json"));

        services.AddSingleton<IRefreshTokenRepository, RefreshTokenRepository>();

        // גם המוצרים עוברים ל-store הגנרי – אחסון אחד לכל האפליקציה, עם נעילה ואטומיות.
        services.AddSingleton<IJsonFileStore<Product>>(sp =>
            new JsonFileStore<Product>(
                sp.GetRequiredService<IConfiguration>(),
                sp.GetRequiredService<IWebHostEnvironment>(),
                sp.GetRequiredService<ILogger<JsonFileStore<Product>>>(),
                fileName: "products.json"));

        return services;
    }
}
