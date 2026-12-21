using Microsoft.AspNetCore.Authorization;

namespace SweetBakery.Security;

/// <summary>
/// דרישה: למשתמש תהיה רמת הרשאה (clearance) של <see cref="MinimumLevel"/> ומעלה.
/// </summary>
/// <remarks>
/// למה requirement נפרד ולא policy עם RequireClaim("clearance_level", "2")?
/// כי RequireClaim בודק שוויון מדויק – "2" לא היה עובר אם רמתו 3.
/// כאן ההשוואה מספרית: 2 עובר מול מינימום 2, וגם מול מינימום 1.
/// </remarks>
public sealed class ClearanceRequirement : IAuthorizationRequirement
{
    /// <summary>רמת ההרשאה המינימלית הנדרשת.</summary>
    public int MinimumLevel { get; }

    /// <summary>
    /// יוצר את הדרישה.
    /// </summary>
    /// <param name="minimumLevel">הרמה המינימלית (1 ומעלה).</param>
    public ClearanceRequirement(int minimumLevel)
    {
        if (minimumLevel < 1)
            throw new ArgumentOutOfRangeException(nameof(minimumLevel), "רמת הרשאה מינימלית חייבת להיות 1 ומעלה.");

        MinimumLevel = minimumLevel;
    }
}
