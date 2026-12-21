using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace SweetBakery.Security;

/// <summary>
/// בודק את דרישת <see cref="ClearanceRequirement"/> מול התביעה
/// <see cref="AppPolicies.ClearanceClaim"/> בטוקן.
/// </summary>
/// <remarks>
/// כללי ההכרעה:
/// 1. מנהל (admin) עובר כל דרישת clearance – גם אם ברמתו רשום מספר נמוך.
///    זו החלטה מוצהרת: Admin = גישה מלאה, ולא "Admin שעובר רק כי יש לו 2".
/// 2. משתמש שאינו מנהל – התביעה חייבת להתקיים, להיות מספר שלם חיובי,
///    ולהיות גדולה או שווה ל-<see cref="ClearanceRequirement.MinimumLevel"/>.
/// 3. תביעה חסרה או לא-מספרית = כישלון (deny-by-default).
///
/// הערה: הטוקן נוצר בשרת בלבד, והלקוח לא יכול "לשכתב" בו תביעות –
/// כל שינוי בחתימה מבטל את אימות ה-JWT.
/// </remarks>
public sealed class ClearanceAuthorizationHandler : AuthorizationHandler<ClearanceRequirement>
{
    /// <inheritdoc />
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        ClearanceRequirement requirement)
    {
        var user = context.User;

        if (user.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        // 1. מנהל עובר כל רמת הרשאה.
        string? role = user.FindFirst(AppPolicies.RoleClaim)?.Value;
        if (string.Equals(role, AppPolicies.AdminRole, StringComparison.Ordinal))
        {
            context.Succeed(requirement);
            return Task.CompletedTask;
        }

        // 2. אחרת – השוואה מספרית של התביעה.
        string? raw = user.FindFirst(AppPolicies.ClearanceClaim)?.Value;

        if (int.TryParse(raw, NumberStyles.None, CultureInfo.InvariantCulture, out int level)
            && level >= requirement.MinimumLevel)
        {
            context.Succeed(requirement);
        }

        // אחרת – לא קוראים ל-Fail: פשוט לא מסמנים Succeed, וה-policy נכשל.
        return Task.CompletedTask;
    }
}

/// <summary>
/// קיצורים קריאים לבדיקת תביעות, כדי שהקונטרולרים לא יבדקו "רווחים" בעצמם.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// מחזיר את מזהה המשתמש מתביעת <c>sub</c>, או <c>null</c> אם היא חסרה
    /// או אינה Guid תקין.
    /// </summary>
    public static Guid? GetUserId(this ClaimsPrincipal principal)
    {
        string? sub = principal.FindFirst("sub")?.Value
                   ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (Guid.TryParse(sub, out Guid id))
            return id;

        return null;
    }

    /// <summary>מחזיר את ערך תביעת התפקיד כפי שהוא בטוקן (אותיות קטנות).</summary>
    public static string? GetRole(this ClaimsPrincipal principal)
        => principal.FindFirst(AppPolicies.RoleClaim)?.Value;
}
