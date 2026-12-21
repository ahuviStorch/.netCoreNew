using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SweetBakery.Interfaces;
using SweetBakery.Models;

namespace SweetBakery.Security;

/// <summary>
/// מימוש <see cref="ITokenService"/> עם HS256.
/// </summary>
/// <remarks>
/// למה HS256 ולא RS256: HS256 חותם עם סוד משותף – מספיק כשהמנפיק והמאמת
/// הם אותו שרת (המקרה שלנו). RS256 דורש זוג מפתחות ומתאים יותר ל-federation;
/// כאן זה overkill.
///
/// למה JsonWebTokenHandler ולא JwtSecurityTokenHandler: השני הוא legacy,
/// איטי יותר, ויש בו "claims mapping" שקט (sub → nameidentifier וכו').
/// ה-JsonWebTokenHandler (Microsoft.IdentityModel.JsonWebTokens) משמר
/// claim names כפי שהם – וזה חשוב כי policies (STEP 3) יסתמכו על שמות:
/// role, clearance_level. אם ה-mapping היה "מתרגם" אותם – ה-policies היו נשברות.
///
/// אף claim לא מכיל PasswordHash או מידע רגיש אחר.
/// </remarks>
public class TokenService : ITokenService
{
    private readonly JwtSettings _settings;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new();

    /// <summary>
    /// יוצר את השירות. מפיק את המפתח פעם אחת (בבנייה) ולא בכל הנפקה.
    /// </summary>
    public TokenService(IOptions<JwtSettings> settingsAccessor)
    {
        _settings = settingsAccessor.Value;

        // ה-validator של JwtSettings כבר רץ ב-Startup (fail-fast).
        // כאן רק מניחים שה-Key תקין ובאורך 32+ בתים.
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.Key));

        // HMAC-SHA256 – הצורה של HS256.
        _credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
    }

    /// <inheritdoc />
    public string CreateAccessToken(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = DateTime.UtcNow;

        // exp = now + 15 דקות (ברירת מחדל).
        var expires = now.AddMinutes(_settings.AccessTokenMinutes);

        // jti – מזהה ייחודי של הטוקן.
        string jti = Guid.NewGuid().ToString("N");

        // תפקיד באנגלית קטנה – "admin", "agent", "user".
        // כך policy (STEP 3) יכול להשוות literal קטן.
        string role = user.Role.ToString().ToLowerInvariant();

        // כל ה-claims בהזהות אחת – לא להשתמש במנגנון Claims הנוסף של
        // SecurityTokenDescriptor, כדי שלא יהיו כפילויות או דריסות.
        var identity = new ClaimsIdentity(new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, jti),
            new Claim("role", role),
            new Claim("clearance_level", user.ClearanceLevel.ToString()),
        });

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _settings.Issuer,
            Audience = _settings.Audience,

            // שלושת הזמנים: iat, nbf, exp. כולם UTC.
            Expires = expires,
            NotBefore = now,
            IssuedAt = now,

            Subject = identity,
            SigningCredentials = _credentials
        };

        return _handler.CreateToken(descriptor);
    }
}
