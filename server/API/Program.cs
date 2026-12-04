using API.BackgroundServices;
using API.Endpoints;
using Infra;
using Service;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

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

// Approval services
builder.Services.AddScoped<ApprovalRepository>();
builder.Services.AddScoped<ApprovalService>();

// Notification and authentication services
builder.Services.AddScoped<NotificationService>();
builder.Services.AddScoped<Authservice>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<UserAccountService>();

builder.Services.AddScoped<AccrualRepository>();
builder.Services.AddScoped<AccrualService>();

if (!bool.TryParse(builder.Configuration["Accrual:AutoRun"], out var accrualAutoRun) || accrualAutoRun)
    builder.Services.AddHostedService<AccrualHostedService>();

builder.Services.AddControllers();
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

app.UseOpenApi();
app.UseSwaggerUi();

app.UseCors("Frontend");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.MapGet("/db-test", (DatabaseConnection db) =>
    $"Forbindelse OK. Employees: {db.Employees.Count()}");

app.MapGet("/api/calendar", async (
    DateOnly fromDate,
    DateOnly toDate,
    CalendarRepository repo) =>
    await repo.GetEventsAsync(fromDate, toDate));

app.MapVacationBalanceEndpoints();
app.MapVacationRequestEndpoints();
app.MapApprovalEndpoints();

app.Run();