using SweetBakery.Models;

namespace SweetBakery.Interfaces;

/// <summary>
/// שירות הנפקת אסימוני גישה (JWT) עבור משתמש.
/// </summary>
/// <remarks>
/// הממשק קיים כדי שה-Controller לא ידע על HS256, claims, timestamps.
/// הוא מבקש "תן לי טוקן למשתמש הזה" ומקבל מחרוזת.
///
/// שים לב: השירות הזה **לא** מסמן את המשתמש כ"מחובר". השרת לא שומר state של טוקנים
/// בטבלה – ה-JWT עצמו הוא ההוכחה. לכן logout לא "מבטל" access token.
/// ביטול של טוקן מתבצע ב-refresh tokens (STEP 5) – וה-refresh הוא שמחליף את
/// ה-access token. access token חי 15 דקות בלבד וזה בדיוק המחיר המקובל.
/// </remarks>
public interface ITokenService
{
    /// <summary>
    /// מפיק אסימון גישה עבור המשתמש. כולל:
    /// sub, role, clearance_level, iss, aud, iat, nbf, jti, exp.
    /// </summary>
    /// <param name="user">המשתמש – השירות קורא Id, UserName, Role, ClearanceLevel.</param>
    /// <returns>מחרוזת JWT חתומה.</returns>
    string CreateAccessToken(User user);
}
