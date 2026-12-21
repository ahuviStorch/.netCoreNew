using SweetBakery.Extensions;
using SweetBakery.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Register services
builder.Services.AddApplicationServices(builder.Configuration);

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Build application
var app = builder.Build();

// Error handling middleware - must be first
app.UseErrorHandling();

// Request logging middleware
app.UseMiddleware<RequestLoggingMiddleware>();

// Swagger UI in Development
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// קבצים סטטיים – ה-UI (wwwroot). לא מפעיל listing, לא נותן גישה ל-App_Data
// כי היא מחוץ ל-wwwroot.
app.UseDefaultFiles();
app.UseStaticFiles();

// אימות לפני הרשאה – الترتيب חובה: UseAuthentication ממלא את HttpContext.User,
// ורק אחריו UseAuthorization יכול להעריך את הפוליסות עליו.
app.UseAuthentication();
app.UseAuthorization();

// Map Controllers
app.MapControllers();

// Seed משתמשים ראשוניים – רץ רק אם users.json ריק, אחרת לא עושה כלום.
await app.SeedUsersAsync();

// Run application
app.Run();