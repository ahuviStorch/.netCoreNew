using SweetBakery.Interfaces;
using SweetBakery.Models;
using SweetBakery.Security;

namespace SweetBakery.Data;

/// <summary>
/// מימוש <see cref="IUsersRepository"/> מעל <see cref="IJsonFileStore{T}"/> של <see cref="User"/>.
/// </summary>
/// <remarks>
/// למה כל הבדיקות והכתיבות עוברות דרך <see cref="IJsonFileStore{T}.UpdateAsync"/>:
/// שם יש הקריאה-והכתיבה תחת נעילה אחת. לכן "בדוק אם שם קיים ואם לא הוסף"
/// אטומי – לא ייתכן מצב שבו שני אנשים נרשמים באותו שם בו-זמנית.
/// </remarks>
public class UsersRepository : IUsersRepository
{
    private readonly IJsonFileStore<User> _store;

    /// <summary>יוצר repository מעל ה-store המוזרק.</summary>
    public UsersRepository(IJsonFileStore<User> store)
    {
        _store = store;
    }

    /// <inheritdoc />
    public async Task<User?> GetByUserNameAsync(
        string userName,
        CancellationToken cancellationToken = default)
    {
        var users = await _store.ReadAllAsync(cancellationToken);

        // השוואה case-insensitive – "Admin" ו-"admin" נחשבים לאותו משתמש.
        // זה בעיקר נוחות, אבל מונע את הבאג הקלאסי של "נרשמתי עם רווח קטן בהתחלה".
        return users.FirstOrDefault(u =>
            string.Equals(u.UserName, userName, StringComparison.OrdinalIgnoreCase));
    }

    /// <inheritdoc />
    public async Task<User?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var users = await _store.ReadAllAsync(cancellationToken);
        return users.FirstOrDefault(u => u.Id == id);
    }

    /// <inheritdoc />
    public async Task<User> AddAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        // הבדיקה והוספה אטומיות – אם בין הבדיקה להוספה יגיע שם אחר,
        // עדיין מובטח שרק אחד ייכנס. ערך "אסור" מאותת החוצה.
        bool duplicate = false;

        await _store.UpdateAsync(current =>
        {
            if (current.Any(u =>
                    string.Equals(u.UserName, user.UserName, StringComparison.OrdinalIgnoreCase)))
            {
                duplicate = true;
                // לא לשנות – מחזירים את הרשימה כמו שהיא, כדי לא לבצע כתיבה מיותרת.
                return current;
            }

            return current.Append(user).ToList();
        }, cancellationToken);

        if (duplicate)
        {
            throw new InvalidOperationException(
                $"User '{user.UserName}' already exists.");
        }

        return user;
    }

    /// <inheritdoc />
    public async Task<bool> UpdateAsync(
        User user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        bool found = false;

        await _store.UpdateAsync(current =>
        {
            var list = current.ToList();
            int index = list.FindIndex(u => u.Id == user.Id);
            if (index < 0) return list; // לא נמצא – אין שינוי

            found = true;
            list[index] = user;
            return list;
        }, cancellationToken);

        return found;
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<(string UserName, string PlainPassword)>> SeedIfEmptyAsync(
        CancellationToken cancellationToken = default)
    {
        // ההגדרה כאן ולא ב-Configuration: אלה נתוני בדיקה בלבד, וזה אותו מקום
        // שבו מפורטים התפקידים והרשאות ה-seed, כך שקל לראות מי מקבל מה.
        // אם תרצה בעתיד שהסיסמה תבוא מקונפיגורציה – לשנות רק את המילון הזה.
        var seeds = new (string UserName, string Password, UserRole Role, int Clearance)[]
        {
            ("admin",   "Admin#1234",   UserRole.Admin, 2),
            ("agent1",  "Agent#1234",   UserRole.Agent, 2),
            ("user1",   "User#1234",    UserRole.User,  1),
            ("agent2",  "Agent#5678",   UserRole.Agent, 1),
        };

        var created = new List<(string UserName, string PlainPassword)>();

        // הסיסמאות עצמן (PlainPassword) נשמרות רק בזיכרון עכשיו,
        // כדי שה-caller יוכל להדפיס אותן פעם אחת. הן לא נכתבות ל-JSON.
        await _store.UpdateAsync(current =>
        {
            // אם כבר יש משתמשים – לא נוגעים בכלום. זו הגנת "אידמפוטנטיות":
            // הרצה שנייה של האפליקציה לא יוצרת כפולים.
            if (current.Count > 0)
            {
                return current;
            }

            var list = new List<User>(current);
            foreach (var seed in seeds)
            {
                list.Add(new User
                {
                    Id = Guid.NewGuid(),
                    UserName = seed.UserName,
                    PasswordHash = PasswordHasher.Hash(seed.Password),
                    Role = seed.Role,
                    ClearanceLevel = seed.Clearance,
                    CreatedAtUtc = DateTime.UtcNow,
                    IsActive = true
                });

                created.Add((seed.UserName, seed.Password));
            }

            return list;
        }, cancellationToken);

        return created;
    }
}
