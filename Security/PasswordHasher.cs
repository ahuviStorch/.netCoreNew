using System.Globalization;
using System.Security.Cryptography;

namespace SweetBakery.Security;

/// <summary>
/// איץ' (hash) סיסמאות בסגנון PBKDF2-SHA256, בפורמט מוכר ומבוסס (סטנדרט ASP.NET Identity).
/// </summary>
/// <remarks>
/// למה PBKDF2 ולא SHA256 רגיל: SHA מהיר – בכוונה. מהירות היא רעה לאיץ' סיסמאות
/// כי היא מאפשרת brute-force עצום. PBKDF2 מאט בכוונה (100,000 סיבובים כברירת מחדל)
/// ומכיל salt אקראי לכל משתמש, כך שטבלת rainbow לא עוזרת.
///
/// למה לא BCrypt/Argon2: הם דורשים חבילה חיצונית. PBKDF2 מובנה ב-.NET, ואין צורך
/// להכניס תלות שלא קיימת כבר בפרויקט. אם תרצה לעבור ל-Argon2 בעתיד – הפורמט
/// (version$algorithm$iterations$salt$subkey) מאפשר זיהוי והעברה הדרגתית.
///
/// פורמט הפלט (כל חלק מופרד ב-'.'):
///   1. version = 1
///   2. PRF     = HMACSHA256 | SHA256 | ... (כמו Identity)
///   3. iterations
///   4. salt    (Base64)
///   5. subkey  (Base64)
///
/// השוואה מזמן-קבוע: <see cref="CryptographicOperations.FixedTimeEquals"/> – כדי
/// שלא ניתן יהיה ללמוד מהזמן כמה בתים מהסיסמה ניחשו נכון.
/// </remarks>
public static class PasswordHasher
{
    private const int DefaultIterations = 100_000;
    private const int SaltSizeBytes = 16;    // 128-bit salt
    private const int SubkeySizeBytes = 32;  // 256-bit derived key
    private const string Version = "1";
    private const string Prf = "HMACSHA256";

    /// <summary>
    /// מפיק hash לסיסמה חדשה עם salt אקראי.
    /// </summary>
    public static string Hash(string password)
    {
        ArgumentNullException.ThrowIfNull(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltSizeBytes);
        byte[] subkey = Rfc2898DeriveBytes.Pbkdf2(
            password: password,
            salt: salt,
            iterations: DefaultIterations,
            hashAlgorithm: HashAlgorithmName.SHA256,
            outputLength: SubkeySizeBytes);

        return string.Join('.',
            Version,
            Prf,
            DefaultIterations.ToString(CultureInfo.InvariantCulture),
            Convert.ToBase64String(salt),
            Convert.ToBase64String(subkey));
    }

    /// <summary>
    /// בודק סיסמה מול hash שמור.
    /// </summary>
    /// <returns><c>true</c> אם הסיסמה מתאימה; אחרת <c>false</c> (כולל פורמט פגום).</returns>
    public static bool Verify(string password, string storedHash)
    {
        // קלט לא תקין – מחזירים false. לא זורקים exception,
        // כי קובץ JSON פגום לא אמור להפיל את זרימת ההתחברות.
        if (string.IsNullOrEmpty(password) || string.IsNullOrEmpty(storedHash))
        {
            return false;
        }

        string[] parts = storedHash.Split('.');
        if (parts.Length != 5) return false;

        if (!int.TryParse(parts[2], NumberStyles.Integer,
                CultureInfo.InvariantCulture, out int iterations) || iterations <= 0)
        {
            return false;
        }

        byte[] salt;
        byte[] expectedSubkey;
        try
        {
            salt = Convert.FromBase64String(parts[3]);
            expectedSubkey = Convert.FromBase64String(parts[4]);
        }
        catch (FormatException)
        {
            return false;
        }

        byte[] actualSubkey = Rfc2898DeriveBytes.Pbkdf2(
            password: password,
            salt: salt,
            iterations: iterations,
            hashAlgorithm: HashAlgorithmName.SHA256,
            outputLength: expectedSubkey.Length);

        return CryptographicOperations.FixedTimeEquals(actualSubkey, expectedSubkey);
    }
}
