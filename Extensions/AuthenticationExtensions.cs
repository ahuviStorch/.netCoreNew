using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using SweetBakery.Security;

namespace SweetBakery.Extensions;

/// <summary>
/// חיבור אימות JWT והרשאה (policies) – במקום אחד, עם הסברים ליד כל החלטה.
/// </summary>
public static class AuthenticationExtensions
{
    /// <summary>
    /// מוסיף אימות Bearer (JWT) עם אימות מלא של מנפיק, קהל, תוקף וחתימה,
    /// ומגדיר את ארבע הפוליסות של המערכת.
    /// </summary>
    /// <remarks>
    /// למה <c>MapInboundClaims = false</c>: ברירת המחדל של JwtBearer ממפה
    /// claim names סטנדרטיים (sub → nameidentifier, role → role קבוע וכו').
    /// אנחנו רוצים את השמות כמו שהם בטוקן (role, clearance_level, sub),
    /// כי הפוליסות והקונטרולרים מסתמכים עליהם בדיוק.
    ///
    /// למה ClockSkew מוקטן ל-30 שניות: ברירת המחדל היא 5 דקות "סובלנות" –
    /// כלומר טוקן שפג תוקפו ממשיך לעבוד עד 5 דקות נוספות. 30 שניות
    /// מספיקות לפער שעונים סביר בין שרתים, בלי להאריך בפועל את חיי הטוקן.
    /// </remarks>
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        JwtSettings settings)
    {
        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                // לא למפות שמות claim – משאירים role / clearance_level / sub כמו שהם.
                options.MapInboundClaims = false;

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    // חתימה: אותו מפתח ש-TokenService חותם בו.
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(settings.Key)),

                    // מי הנפיק ומי מיועד – מונע טוקן מ"מערכת אחרת" עם אותו מפתח.
                    ValidateIssuer = true,
                    ValidIssuer = settings.Issuer,

                    ValidateAudience = true,
                    ValidAudience = settings.Audience,

                    // תוקף: exp / nbf נבדקים. iat לא נבדק (הוא מידע בלבד).
                    ValidateLifetime = true,
                    RequireExpirationTime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),

                    // שם התביעה של התפקיד – כדי ש-RoleClaimType יכובד גם ב-API עתידי.
                    RoleClaimType = AppPolicies.RoleClaim,
                    NameClaimType = "sub"
                };

                options.Events = new JwtBearerEvents
                {
                    // 401 "יבש" בלי גוף – ה-UI לא צריך הודעה, רק סטטוס.
                    // שים לב: לעולם לא לרשום כאן את הטוקן ללוג.
                    OnAuthenticationFailed = ctx =>
                    {
                        ctx.HttpContext.RequestServices
                            .GetRequiredService<ILoggerFactory>()
                            .CreateLogger("SweetBakery.Auth")
                            .LogWarning("אימות JWT נכשל: {Reason}", ctx.Exception.GetType().Name);
                        return Task.CompletedTask;
                    },

                    OnChallenge = ctx =>
                    {
                        // לא לתת ל-middleware לכתוב גוף ברירת-מחדל (טקסט באנגלית).
                        ctx.HandleResponse();
                        ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        return Task.CompletedTask;
                    },

                    OnForbidden = ctx =>
                    {
                        // מחובר אך חסר הרשאה – 403 מפורש ולא 500/דף שגיאה.
                        ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            // Admin – תפקיד admin בלבד.
            options.AddPolicy(AppPolicies.Admin, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireClaim(AppPolicies.RoleClaim, AppPolicies.AdminRole));

            // Agent – סוכן או מנהל. admin נכלל במפורש, כי "Admin passes every policy".
            options.AddPolicy(AppPolicies.Agent, policy =>
                policy.RequireAuthenticatedUser()
                      .RequireClaim(AppPolicies.RoleClaim,
                          AppPolicies.AgentRole, AppPolicies.AdminRole));

            // רמת הרשאה 1 – כל משתמש מחובר שעבר את מנגנון ה-clearance.
            options.AddPolicy(AppPolicies.ClearanceLevel1, policy =>
                policy.RequireAuthenticatedUser()
                      .AddRequirements(new ClearanceRequirement(1)));

            // רמת הרשאה 2 – סוכן/מנהל לפי ה-seed (וגם כל מי שיש לו clearance 2).
            options.AddPolicy(AppPolicies.ClearanceLevel2, policy =>
                policy.RequireAuthenticatedUser()
                      .AddRequirements(new ClearanceRequirement(2)));
        });

        // ה-handler של ה-clearance. Singleton – נטול state, וכך ממליץ ה-API.
        services.AddSingleton<IAuthorizationHandler, ClearanceAuthorizationHandler>();

        return services;
    }
}
