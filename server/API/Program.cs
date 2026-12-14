using API.BackgroundServices;
using API.Controllers;
using System.Text;
using Infra.Database;
using Infra.Entities;
using Infra.Repositories;
using LinqToDB.Async;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Service.Accrual;
using Service.Approvals;
using Service.Authentication;
using Service.Notifications;
using Service.VacationBalances;
using Service.VacationObstacles;
using Service.VacationRequests;

var builder = WebApplication.CreateBuilder(args);

var cs = builder.Configuration.GetConnectionString("DefaultConnection")
         ?? builder.Configuration.GetConnectionString("Default")
         ?? throw new InvalidOperationException("Connection string mangler");

builder.Services.AddScoped(_ => new DatabaseConnection(cs));
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddScoped<CalendarRepository>();
builder.Services.AddScoped<VacationBalanceRepository>();
builder.Services.AddScoped<VacationBalanceService>();
builder.Services.AddScoped<VacationRequestRepository>();
builder.Services.AddScoped<VacationRequestService>();
builder.Services.AddScoped<WorkScheduleRepository>();
builder.Services.AddScoped<VacationObstacleRepository>();
builder.Services.AddScoped<VacationObstacleService>();

// Approval services
builder.Services.AddScoped<ApprovalRepository>();
builder.Services.AddScoped<ApprovalService>();

// Notification and authentication services
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<UserAccountService>();

builder.Services.AddScoped<AccrualRepository>();
builder.Services.AddScoped<AccrualService>();

if (!bool.TryParse(builder.Configuration["Accrual:AutoRun"], out var accrualAutoRun) || accrualAutoRun)
    builder.Services.AddHostedService<AccrualHostedService>();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddOpenApiDocument();

var jwtSection = builder.Configuration.GetSection("Jwt");
var jwtSecret = jwtSection["Secret"]
                ?? throw new InvalidOperationException("Jwt:Secret is not configured.");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtSection["Issuer"] ?? "AbsencePlanning",
            ValidateAudience = true,
            ValidAudience = jwtSection["Audience"] ?? "AbsencePlanning",
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtSecret)),
            ValidateLifetime = true
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
        policy.WithOrigins("http://localhost:3000")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

var app = builder.Build();

// Opretter den første SystemOwner, hvis der ikke findes nogen
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<DatabaseConnection>();
    var authService = scope.ServiceProvider.GetRequiredService<AuthService>();
    var password = app.Configuration["Seed:SystemOwnerPassword"];

    if (!string.IsNullOrEmpty(password)
        && !await db.UserAccounts.AnyAsync(u => u.RoleName == Roles.SystemOwner && !u.IsDeleted))
    {
        await authService.RegisterAsync("System", "Owner", "admin@example.com", password, "admin123", Roles.SystemOwner);
    }

    await authService.AssignDefaultSchedulesToExistingEmployeesAsync();
}

app.UseOpenApi();
app.UseSwaggerUi();

app.UseDefaultFiles();
app.UseStaticFiles();

app.UseCors("Frontend");
app.UseAuthentication();
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true)
    {
        var userAccountId = context.User.GetUserAccountId();
        if (userAccountId is null)
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        var db = context.RequestServices.GetRequiredService<DatabaseConnection>();
        if (!await db.UserAccounts.AnyAsync(
                account => account.UserAccountId == userAccountId && !account.IsDeleted))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }
    }

    await next();
});
app.UseAuthorization();

app.MapControllers();

app.MapGet("/db-test", (DatabaseConnection db) =>
    $"Forbindelse OK. Employees: {db.Employees.Count()}")
    .RequireAuthorization();

app.MapFallbackToFile("index.html");

app.Run();