namespace SweetBakery.Models;

/// <summary>
/// תפקידי משתמשים במערכת. התפקיד נקבע על-ידי השרת בזמן יצירת משתמש –
/// ולעולם לא מגיע מבקשה של הלקוח.
/// </summary>
public enum UserRole
{
    /// <summary>משתמש קצה: קורא נתונים ברמת הרשאה נמוכה.</summary>
    User = 0,

    /// <summary>סוכן/עובד: גישה לפעולות תפעוליות. נכלל גם ב-policy של Admin.</summary>
    Agent = 1,

    /// <summary>מנהל: גישה מלאה, כולל כל מה ש-Agent יכול לעשות.</summary>
    Admin = 2
}
