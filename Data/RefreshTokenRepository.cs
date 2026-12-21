using SweetBakery.Interfaces;
using SweetBakery.Models;

namespace SweetBakery.Data;

/// <summary>
/// מימוש <see cref="IRefreshTokenRepository"/> מעל <see cref="IJsonFileStore{T}"/> של <see cref="RefreshToken"/>.
/// </summary>
/// <remarks>
/// כל הפעולות עוברות דרך <see cref="IJsonFileStore{T}.UpdateAsync"/> – קריאה-שינוי-כתיבה
/// תחת נעילה אחת. זה חשוב במיוחד ל-rotation: אם שני refresh מגיעים במקביל עם אותו
/// אסימון, רק אחד ימצא אותו פעיל ויבטל אותו; השני יראה אותו כבר מבוטל ויידחה.
/// </remarks>
public class RefreshTokenRepository : IRefreshTokenRepository
{
    private readonly IJsonFileStore<RefreshToken> _store;

    /// <summary>יוצר repository מעל ה-store המוזרק.</summary>
    public RefreshTokenRepository(IJsonFileStore<RefreshToken> store)
    {
        _store = store;
    }

    /// <inheritdoc />
    public async Task AddAsync(RefreshToken token, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(token);

        await _store.UpdateAsync(current => current.Append(token).ToList(), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<RefreshToken?> GetByHashAsync(
        string tokenHash,
        CancellationToken cancellationToken = default)
    {
        var tokens = await _store.ReadAllAsync(cancellationToken);

        // השוואה Ordinal – ה-hash הוא Base64 קנוני, לא שם משתמש.
        return tokens.FirstOrDefault(t =>
            string.Equals(t.TokenHash, tokenHash, StringComparison.Ordinal));
    }

    /// <inheritdoc />
    public async Task<bool> RevokeAsync(
        string tokenHash,
        DateTime revokedAtUtc,
        string? replacedByTokenHash = null,
        CancellationToken cancellationToken = default)
    {
        bool revoked = false;

        await _store.UpdateAsync(current =>
        {
            var list = current.ToList();
            int index = list.FindIndex(t =>
                string.Equals(t.TokenHash, tokenHash, StringComparison.Ordinal));

            // לא נמצא, או כבר בוטל – אין שינוי.
            if (index < 0 || list[index].RevokedAtUtc is not null)
            {
                return list;
            }

            var existing = list[index];
            list[index] = new RefreshToken
            {
                Id = existing.Id,
                TokenHash = existing.TokenHash,
                UserId = existing.UserId,
                CreatedAtUtc = existing.CreatedAtUtc,
                ExpiresAtUtc = existing.ExpiresAtUtc,
                RevokedAtUtc = revokedAtUtc,
                ReplacedByTokenHash = replacedByTokenHash
            };

            revoked = true;
            return list;
        }, cancellationToken);

        return revoked;
    }

    /// <inheritdoc />
    public async Task<int> RevokeAllForUserAsync(
        Guid userId,
        DateTime revokedAtUtc,
        CancellationToken cancellationToken = default)
    {
        int count = 0;

        await _store.UpdateAsync(current =>
        {
            var list = current.ToList();
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i];
                if (t.UserId == userId && t.RevokedAtUtc is null)
                {
                    list[i] = new RefreshToken
                    {
                        Id = t.Id,
                        TokenHash = t.TokenHash,
                        UserId = t.UserId,
                        CreatedAtUtc = t.CreatedAtUtc,
                        ExpiresAtUtc = t.ExpiresAtUtc,
                        RevokedAtUtc = revokedAtUtc,
                        ReplacedByTokenHash = t.ReplacedByTokenHash
                    };
                    count++;
                }
            }

            return list;
        }, cancellationToken);

        return count;
    }
}
