using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SweetBakery.Interfaces;
using SweetBakery.Models;
using SweetBakery.Models.Dtos;
using SweetBakery.Security;

namespace SweetBakery.Controllers;

/// <summary>
/// נקודות קצה של אימות: register, login, refresh, logout, me.
/// </summary>
/// <remarks>
/// סטטוס:
/// - STEP 4: login מומש (בדיקת סיסמה מול ה-hash + הנפקת JWT).
/// - STEP 5: refresh cookie (HttpOnly, Secure, SameSite=Strict) + rotation + logout
///   שמנקה cookie ומבטל את הרשומה בשרת.
/// - STEP 6: register מלא + /me (הושלם).
///
/// **אבטחה:** ה-Controller לא רושם ללוג סיסמה או טוקן, ולא מחזיר PasswordHash
/// בשום תגובה. כל ההחלטות (מי משתמש, האם פעיל, איזה role) נלקחות מהשרת/קובץ
/// המשתמשים – לא מגוף הבקשה.
/// </remarks>
[ApiController]
[Route("auth")]
public class AuthController : ControllerBase
{
    private readonly IUsersRepository _users;
    private readonly ITokenService _tokens;
    private readonly IRefreshTokenService _refreshTokens;
    private readonly ILogger<AuthController> _logger;

    /// <summary>
    /// יוצר את ה-Controller עם ה-repository של המשתמשים, שירות הטוקנים
    /// ושירות אסימוני הרענון.
    /// </summary>
    public AuthController(
        IUsersRepository users,
        ITokenService tokens,
        IRefreshTokenService refreshTokens,
        ILogger<AuthController> logger)
    {
        _users = users;
        _tokens = tokens;
        _refreshTokens = refreshTokens;
        _logger = logger;
    }

    /// <summary>אורך מינימלי של סיסמה בהרשמה.</summary>
    private const int MinPasswordLength = 8;

    /// <summary>אורך מקסימלי של סיסמה – מונע ניצול של PBKDF2 על קלט ענק.</summary>
    private const int MaxPasswordLength = 128;

    /// <summary>אורך מקסימלי של שם משתמש.</summary>
    private const int MaxUserNameLength = 32;

    /// <summary>
    /// POST /auth/register – יצירת חשבון חדש.
    /// </summary>
    /// <remarks>
    /// זרימה:
    /// 1. בדיקת קלט: שם משתמש וסיסמה לא ריקים, אורכים סבירים, ושם המשתמש
    ///    מכיל רק אותיות (אנגלית/עברית), ספרות, נקודה, מקף או קו תחתון → 400.
    /// 2. השרת קובע בעצמו: Role = User, ClearanceLevel = 1, IsActive = true.
    ///    שדות כאלה בגוף הבקשה מתעלמים – <see cref="RegisterRequest"/> לא מכיל אותם.
    /// 3. איצ'ה של הסיסמה (PBKDF2) – הסיסמה הגלויה לא נשמרת בשום מקום.
    /// 4. הוספה אטומית ל-users.json; שם קיים (case-insensitive) → 400.
    /// 5. תגובה 201 עם <see cref="UserDto"/> בלבד – בלי PasswordHash, בלי טוקנים.
    ///    לא מתחברים אוטומטית: המשתמש עובר למסך ההתחברות.
    ///
    /// למה 400 גם לשם קיים: כך ה-UI (register.html) מציג הודעה אחת אחידה,
    /// ולא חושפים דרך קוד הסטטוס אם השם תפוס או לא תקין.
    /// </remarks>
    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        // 1. בדיקת קלט.
        if (request is null ||
            string.IsNullOrWhiteSpace(request.UserName) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { message = "נדרשים שם משתמש וסיסמה." });
        }

        string userName = request.UserName.Trim();

        if (!IsValidUserName(userName))
        {
            return BadRequest(new { message = "שם משתמש לא תקין." });
        }

        if (request.Password.Length < MinPasswordLength ||
            request.Password.Length > MaxPasswordLength)
        {
            return BadRequest(new
            {
                message = $"הסיסמה חייבת להכיל בין {MinPasswordLength} ל-{MaxPasswordLength} תווים."
            });
        }

        // 2. המשתמש נבנה בשרת – התפקיד ורמת ההרשאה קבועים, לא מגוף הבקשה.
        var user = new User
        {
            Id = Guid.NewGuid(),
            UserName = userName,
            PasswordHash = PasswordHasher.Hash(request.Password),
            Role = UserRole.User,
            ClearanceLevel = 1,
            CreatedAtUtc = DateTime.UtcNow,
            IsActive = true
        };

        // 3. הוספה אטומית. שם קיים → InvalidOperationException → 400.
        try
        {
            await _users.AddAsync(user, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            _logger.LogWarning(
                "הרשמה נדחתה – שם המשתמש '{UserName}' כבר קיים.",
                userName);

            return BadRequest(new { message = "שם המשתמש כבר קיים." });
        }

        // לוג בלי סיסמה ובלי hash.
        _logger.LogInformation(
            "נרשם משתמש חדש '{UserName}' (role={Role}, clearance={Clearance}).",
            user.UserName, user.Role, user.ClearanceLevel);

        // 4. תגובה בטוחה: UserDto בלבד. Location מפנה ל-/auth/me.
        UserDto dto = ToDto(user);
        return Created($"/auth/me", dto);
    }

    /// <summary>
    /// בודק ששם משתמש מכיל רק אותיות (עברית/אנגלית), ספרות, '.', '-' או '_'.
    /// </summary>
    private static bool IsValidUserName(string userName)
    {
        if (userName.Length is 0 or > MaxUserNameLength)
            return false;

        foreach (char c in userName)
        {
            bool allowed = char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_';
            if (!allowed)
                return false;
        }

        return true;
    }

    /// <summary>ממיר <see cref="User"/> ל-<see cref="UserDto"/> – בלי PasswordHash.</summary>
    private static UserDto ToDto(User user) => new()
    {
        Id = user.Id,
        UserName = user.UserName,
        Role = user.Role.ToString().ToLowerInvariant(),
        ClearanceLevel = user.ClearanceLevel,
        CreatedAtUtc = user.CreatedAtUtc
    };

    /// <summary>
    /// POST /auth/login – התחברות וקבלת אסימון גישה + cookie של אסימון רענון.
    /// </summary>
    /// <remarks>
    /// זרימה:
    /// 1. בדיקת קלט: שם משתמש וסיסמה חייבים להיות לא ריקים → 400.
    /// 2. חיפוש המשתמש לפי שם (case-insensitive) ב-users.json.
    /// 3. אימות הסיסמה מול ה-hash השמור (PBKDF2, השוואה בזמן קבוע).
    /// 4. בדיקת IsActive – משתמש לא-פעיל לא מתחבר גם עם סיסמה נכונה.
    /// 5. הנפקת JWT עם ה-role וה-clearance_level מהמשתמש השמור בשרת.
    /// 6. הנפקת אסימון רענון (נשמר כ-hash בלבד) והצבתו כ-cookie HttpOnly.
    ///
    /// למה הודעת שגיאה אחידה ל-401: אם נבדיל בין "משתמש לא קיים" ל"סיסמה שגויה",
    /// נותנים לתוקף כלי לגלות אילו שמות משתמש קיימים (user enumeration).
    /// לכן גם משתמש לא-פעיל מקבל את אותה הודעה כללית.
    ///
    /// למה לא להחזיר User עם PasswordHash: התגובה היא <see cref="AuthResponse"/>
    /// בלבד – שדה אחד: accessToken. אסימון הרענון נמצא ב-cookie HttpOnly
    /// והדפדפן שולח אותו אוטומטית ל-/auth/refresh; ה-JS לא רואה אותו.
    /// </remarks>
    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        // 1. קלט חסר – 400. לא מבדילים איזה שדה חסר (לא חושפים מידע מיותר).
        if (request is null ||
            string.IsNullOrWhiteSpace(request.UserName) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest(new { message = "נדרשים שם משתמש וסיסמה." });
        }

        // 2. חיפוש המשתמש. שם משתמש לא קיים – אותה תשובה כמו סיסמה שגויה.
        User? user = await _users.GetByUserNameAsync(request.UserName, cancellationToken);

        // 3. אימות הסיסמה. PasswordHasher.Verify מחזיר false גם אם ה-hash פגום.
        //    שים לב: אם user הוא null – לא קוראים ל-Verify (אין hash להשוות אליו).
        bool passwordValid = user is not null &&
                             PasswordHasher.Verify(request.Password, user.PasswordHash);

        // 4. משתמש לא-פעיל נחשב כ"התחברות נכשלה" – אותה תשובה 401.
        if (user is null || !passwordValid || !user.IsActive)
        {
            // לוג בלי סיסמה ובלי טוקן – רק שם משתמש (או "unknown") וסיבה כללית.
            _logger.LogWarning(
                "התחברות נכשלה עבור שם משתמש '{UserName}'.",
                user?.UserName ?? request.UserName);

            return Unauthorized(new { message = "שם משתמש או סיסמה שגויים." });
        }

        // 5. הנפקת אסימון גישה. ה-role וה-clearance_level נלקחים מהמשתמש
        //    השמור בשרת – לעולם לא מגוף הבקשה.
        string accessToken = _tokens.CreateAccessToken(user);

        // 6. הנפקת אסימון רענון והצבתו כ-cookie HttpOnly/Secure/SameSite=Strict.
        //    הערך הגלוי נשלח רק ב-Set-Cookie; בקובץ נשמר ה-hash בלבד.
        var (plainRefresh, refreshExpiresAtUtc) =
            await _refreshTokens.IssueAsync(user.Id, cancellationToken);

        Response.Cookies.Append(
            RefreshCookie.Name,
            plainRefresh,
            RefreshCookie.CreateOptions(refreshExpiresAtUtc));

        _logger.LogInformation(
            "התחברות מוצלחת עבור שם משתמש '{UserName}' (role={Role}).",
            user.UserName, user.Role);

        // תגובה: רק accessToken. אין PasswordHash, אין שדות פנימיים.
        return Ok(new AuthResponse { AccessToken = accessToken });
    }

    /// <summary>
    /// POST /auth/refresh – חידוש אסימון הגישה דרך ה-cookie של refresh.
    /// </summary>
    /// <remarks>
    /// זרימה:
    /// 1. קריאת ה-cookie (אם אין – 401).
    /// 2. אימות ה-hash מול refresh-tokens.json + rotation: הישן מבוטל, חדש נוצר.
    /// 3. המשתמש נטען מחדש מהשרת – ה-role וה-clearance_level בטוקן החדש
    ///    משקפים את המצב הנוכחי (לא את מה שהיה בהתחברות).
    /// 4. הצבת ה-cookie החדש והחזרת accessToken חדש.
    ///
    /// אם ה-cookie לא תקין – מנקים אותו (Delete) ומחזירים 401, כדי שהדפדפן
    /// לא ימשיך לשלוח אסימון מת.
    /// </remarks>
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(CancellationToken cancellationToken)
    {
        string? plainRefresh = Request.Cookies[RefreshCookie.Name];

        if (string.IsNullOrWhiteSpace(plainRefresh))
        {
            return Unauthorized(new { message = "אין אסימון רענון." });
        }

        RefreshRotationResult? result =
            await _refreshTokens.RotateAsync(plainRefresh, cancellationToken);

        if (result is null)
        {
            // אסימון לא קיים / פג / בוטל / המשתמש לא פעיל – מנקים cookie ומחזירים 401.
            Response.Cookies.Delete(RefreshCookie.Name, RefreshCookie.DeleteOptions());
            _logger.LogWarning("ניסיון רענון עם אסימון לא תקין נדחה.");
            return Unauthorized(new { message = "אסימון הרענון אינו תקף." });
        }

        // אסימון גישה חדש – ה-claims נלקחים מהמשתמש הנוכחי (result.User).
        string accessToken = _tokens.CreateAccessToken(result.User);

        Response.Cookies.Append(
            RefreshCookie.Name,
            result.PlainToken,
            RefreshCookie.CreateOptions(result.ExpiresAtUtc));

        _logger.LogInformation(
            "רענון אסימון מוצלח עבור שם משתמש '{UserName}'.",
            result.User.UserName);

        return Ok(new AuthResponse { AccessToken = accessToken });
    }

    /// <summary>
    /// POST /auth/logout – ניקוי ה-cookie וביטול הטוקן בשרת.
    /// </summary>
    /// <remarks>
    /// **שני צעדים חובה:**
    /// 1. ביטול הרשומה ב-refresh-tokens.json (RevokedAtUtc) – כך שגם אם מישהו
    ///    העתיק את ה-cookie, הוא לא יוכל להשתמש בו יותר.
    /// 2. מחיקת ה-cookie מהדפדפן (Delete עם אותם Path/SameSite).
    ///
    /// ה-access token (JWT) לא ניתן לביטול – הוא חי 15 דקות בלבד. הלקוח מוחק
    /// אותו מהזיכרון. לכן logout מחזיר 204 גם אם אין cookie (אידמפוטנטי).
    /// </remarks>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        string? plainRefresh = Request.Cookies[RefreshCookie.Name];

        if (!string.IsNullOrWhiteSpace(plainRefresh))
        {
            await _refreshTokens.RevokeAsync(plainRefresh, cancellationToken);
        }

        // מחיקת ה-cookie – גם אם לא היה קיים, אין נזק.
        Response.Cookies.Delete(RefreshCookie.Name, RefreshCookie.DeleteOptions());

        _logger.LogInformation("יציאה בוצעה – ה-cookie נוקה והאסימון בוטל.");
        return NoContent();
    }

    /// <summary>
    /// GET /auth/me – פרטי המשתמש המחובר (מוגן ב-[Authorize]).
    /// </summary>
    /// <remarks>
    /// זרימה:
    /// 1. ה-JWT נבדק על-ידי ה-middleware; בלי טוקן תקין – 401 (OnChallenge).
    /// 2. מזהה המשתמש נלקח מתביעת sub בטוקן (לא מפרמטר של הבקשה).
    /// 3. המשתמש נטען מחדש מ-users.json – כך שהתשובה משקפת את המצב
    ///    הנוכחי (role, clearance, IsActive), ולא רק את מה שהיה בטוקן.
    /// 4. משתמש לא נמצא או לא פעיל → 401.
    /// 5. מחזיר <see cref="UserDto"/> בלבד – אין PasswordHash ואין טוקנים.
    /// </remarks>
    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        Guid? userId = User.GetUserId();
        if (userId is null)
        {
            return Unauthorized();
        }

        User? user = await _users.GetByIdAsync(userId.Value, cancellationToken);
        if (user is null || !user.IsActive)
        {
            return Unauthorized();
        }

        return Ok(ToDto(user));
    }
}
