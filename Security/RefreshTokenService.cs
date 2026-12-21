using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using SweetBakery.Interfaces;
using SweetBakery.Models;

namespace SweetBakery.Security;

/// <summary>
/// מימוש <see cref="IRefreshTokenService"/> מעל <see cref="IRefreshTokenRepository"/>
/// ו-<see cref="IUsersRepository"/>.
/// </summary>
/// <remarks>
/// **יצירת האסימון:** 64 בתים אקראיים מ-<see cref="RandomNumberGenerator"/> (CSPRNG),
/// מוצגים כ-Base64Url (ללא + / = – בטוח ל-cookie). 512 ביט אנטרופיה – לא ניתן לניחוש.
///
/// **מה נשמר:** SHA-256 של האסימון, לא האסימון עצמו. ה-hash משמש כמפתח חיפוש.
/// למה לא PBKDF2 כאן: PBKDF2 נועד לסודות חלשים שאפשר לנחש (סיסמאות). אסימון
/// אקראי של 512 ביט לא ניתן לניחוש, ולכן hash מהיר מספיק – והחיפוש ב-O(1).
///
/// **rotation:** בכל refresh האסימון הישן מסומן כבוטל (RevokedAtUtc + ReplacedByTokenHash)
/// ונוצר חדש. אם אסימון שכבר בוטל מוצג שוב – נדחה. זו הגנה מפני replay של אסימון שנגנב.
///
/// **תוקף:** ExpiresAtUtc = DateTime.UtcNow + Jwt:RefreshTokenDays (ברירת מחדל 7 ימים).
/// </remarks>
public class RefreshTokenService : IRefreshTokenService
{
    private const int TokenSizeBytes = 64;

    private readonly IRefreshTokenRepository _tokens;
    private readonly IUsersRepository _users;
    private readonly JwtSettings _settings;

    /// <summary>יוצר את השירות עם ה-repositories וההגדרות המוזרקים.</summary>
    public RefreshTokenService(
        IRefreshTokenRepository tokens,
        IUsersRepository users,
        IOptions<JwtSettings> settingsAccessor)
    {
        _tokens = tokens;
        _users = users;
        _settings = settingsAccessor.Value;
    }

    /// <inheritdoc />
    public async Task<(string PlainToken, DateTime ExpiresAtUtc)> IssueAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var expiresAtUtc = now.AddDays(_settings.RefreshTokenDays);

        string plainToken = GeneratePlainToken();
        string tokenHash = HashToken(plainToken);

        await _tokens.AddAsync(new RefreshToken
        {
            Id = Guid.NewGuid(),
            TokenHash = tokenHash,
            UserId = userId,
            CreatedAtUtc = now,
            ExpiresAtUtc = expiresAtUtc
        }, cancellationToken);

        return (plainToken, expiresAtUtc);
    }

    /// <inheritdoc />
    public async Task<RefreshRotationResult?> RotateAsync(
        string plainToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
        {
            return null;
        }

        string oldHash = HashToken(plainToken);
        RefreshToken? existing = await _tokens.GetByHashAsync(oldHash, cancellationToken);

        var now = DateTime.UtcNow;

        // לא קיים / בוטל / פג תוקף – דחייה שקטה. לא מבדילים בין המקרים
        // כדי לא לחשוף מידע על אסימונים.
        if (existing is null ||
            existing.RevokedAtUtc is not null ||
            existing.ExpiresAtUtc <= now)
        {
            return null;
        }

        // המשתמש חייב עדיין להיות קיים ופעיל – אחרת לא מנפיקים אסימון חדש.
        User? user = await _users.GetByIdAsync(existing.UserId, cancellationToken);
        if (user is null || !user.IsActive)
        {
            // אם המשתמש הושבת – מבטלים את האסימון כדי שלא יישאר "תלוי באוויר".
            await _tokens.RevokeAsync(oldHash, now, cancellationToken: cancellationToken);
            return null;
        }

        // rotation: מנפיקים חדש, ואז מבטלים את הישן עם קישור לחדש.
        // אם בין השניים מישהו הצליח להשתמש בישן – RevokeAsync יחזיר false,
        // אבל ה-store נעול ולכן בפועל אין מרוץ.
        var (newPlain, newExpires) = await IssueAsync(user.Id, cancellationToken);
        string newHash = HashToken(newPlain);

        bool revoked = await _tokens.RevokeAsync(oldHash, now, newHash, cancellationToken);
        if (!revoked)
        {
            // מישהו כבר ביטל את הישן (למשל logout במקביל) – מבטלים גם את החדש
            // ומחזירים null, כדי לא להנפיק אסימון "יתום".
            await _tokens.RevokeAsync(newHash, now, cancellationToken: cancellationToken);
            return null;
        }

        return new RefreshRotationResult
        {
            User = user,
            PlainToken = newPlain,
            ExpiresAtUtc = newExpires
        };
    }

    /// <inheritdoc />
    public async Task<bool> RevokeAsync(string plainToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(plainToken))
        {
            return false;
        }

        string tokenHash = HashToken(plainToken);
        return await _tokens.RevokeAsync(tokenHash, DateTime.UtcNow, cancellationToken: cancellationToken);
    }

    /// <inheritdoc />
    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return _tokens.RevokeAllForUserAsync(userId, DateTime.UtcNow, cancellationToken);
    }

    /// <summary>מייצר אסימון אקראי גלוי בפורמט Base64Url.</summary>
    private static string GeneratePlainToken()
    {
        byte[] bytes = RandomNumberGenerator.GetBytes(TokenSizeBytes);
        return Base64UrlEncode(bytes);
    }

    /// <summary>
    /// מחשב SHA-256 של האסימון הגלוי ומחזיר Base64.
    /// </summary>
    private static string HashToken(string plainToken)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToBase64String(hash);
    }

    /// <summary>Base64Url ללא ריפוד – תווים בטוחים ל-cookie.</summary>
    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}
