using System.Text;
using System.Text.Json.Serialization;
using EduVerse.Api.Data;
using EduVerse.Api.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database: SQLite by default, SQL Server by changing one setting ----------
// Database:Provider = "Sqlite" (default) or "SqlServer".
// The matching connection string is read from ConnectionStrings:Sqlite or ConnectionStrings:SqlServer.
var provider = config["Database:Provider"] ?? "Sqlite";
var useSqlServer = provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase);
var connectionString = useSqlServer
    ? config.GetConnectionString("SqlServer")
    : config.GetConnectionString("Sqlite");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException("No connection string found for provider '" + provider + "'. Check ConnectionStrings in appsettings.json.");
}

builder.Services.AddDbContext<AppDbContext>(options =>
{
    if (useSqlServer) options.UseSqlServer(connectionString);
    else options.UseSqlite(connectionString);
});

// ---------- Our services ----------
builder.Services.AddSingleton<PasswordService>();
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<AttendanceTokenService>();
builder.Services.AddSingleton<FileStorageService>();
builder.Services.AddScoped<CourseAccess>();
builder.Services.AddScoped<MaterialContentService>();
builder.Services.AddHttpClient<GeminiService>(client => client.Timeout = TimeSpan.FromSeconds(90));

// ---------- JWT login ----------
var jwtKey = config["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || jwtKey.Length < 32)
{
    throw new InvalidOperationException("Jwt:Key in appsettings.json must be at least 32 characters long.");
}

builder.Services
    // JWT stays the DEFAULT scheme, so /api endpoints and Swagger behave exactly as before.
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = config["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = config["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    })
    // Cookie login for the server-rendered web UI, used ONLY where a controller asks for it
    // with [Authorize(AuthenticationSchemes = CookieAuthenticationDefaults.AuthenticationScheme)].
    // API controllers never name this scheme, so they keep requiring the JWT bearer token.
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(12);
    });
builder.Services.AddAuthorization();

// ---------- Web API + server-rendered web UI ----------
// AddControllersWithViews is a superset of AddControllers: every /api controller keeps
// working as before, and the Razor Views for the web UI are compiled too.
builder.Services.AddControllersWithViews().AddJsonOptions(o =>
{
    // Leave out null fields (for example the hidden "isCorrect" for students).
    o.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});
builder.Services.AddCors(o => o.AddPolicy("AllowAll", p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "EduVerse API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Log in with POST /api/auth/login, then paste the token here (without the word Bearer)."
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
            new string[] { }
        }
    });
});

var app = builder.Build();

// ---------- Lecture location check: dotnet run -- --location-check ----------
if (args.Contains("--location-check"))
{
    using var locScope = app.Services.CreateScope();
    var locDb = locScope.ServiceProvider.GetRequiredService<EduVerse.Api.Data.AppDbContext>();
    locDb.Database.EnsureCreated();
    Console.WriteLine("=== location check: " + await EduVerse.Api.Services.LocationSetup.CheckAsync(locDb));
    return;
}

// ---------- Course calendar check: dotnet run -- --calendar-check ----------
if (args.Contains("--calendar-check"))
{
    using var calScope = app.Services.CreateScope();
    var calDb = calScope.ServiceProvider.GetRequiredService<EduVerse.Api.Data.AppDbContext>();
    calDb.Database.EnsureCreated();
    await EduVerse.Api.Data.DbSeeder.SeedAsync(calDb,
        calScope.ServiceProvider.GetRequiredService<EduVerse.Api.Services.PasswordService>(),
        calScope.ServiceProvider.GetRequiredService<EduVerse.Api.Services.FileStorageService>());
    Console.WriteLine("=== calendar check ===");
    var calDemo = await EduVerse.Api.Services.CalendarSetup.SeedDemoAsync(calDb);
    Console.WriteLine("demo: " + calDemo + " events added");
    Console.WriteLine(await EduVerse.Api.Services.CalendarSetup.ReportAsync(calDb));
    return;
}

// ---------- One-shot demo top-up: dotnet run -- --demo-topup ----------
if (args.Contains("--demo-topup"))
{
    using var topUpScope = app.Services.CreateScope();
    var topUpDb = topUpScope.ServiceProvider.GetRequiredService<AppDbContext>();
    topUpDb.Database.EnsureCreated();
    await EduVerse.Api.Services.CalendarSetup.EnsureAsync(topUpDb);
    await EduVerse.Api.Services.LocationSetup.EnsureAsync(topUpDb);
    await EduVerse.Api.Services.FeedbackSetup.EnsureAsync(topUpDb);
    await EduVerse.Api.Services.GradebookSetup.EnsureAsync(topUpDb);
    var summary = await DemoTopUp.RunAsync(
        topUpDb,
        topUpScope.ServiceProvider.GetRequiredService<PasswordService>(),
        topUpScope.ServiceProvider.GetRequiredService<FileStorageService>());
    Console.WriteLine("=== demo data ===");
    Console.WriteLine(summary);
    return;
}

// ---------- One-shot gradebook demo data: dotnet run -- --gradebook-demo ----------
if (args.Contains("--gradebook-demo"))
{
    using var gbScope = app.Services.CreateScope();
    var gbDb = gbScope.ServiceProvider.GetRequiredService<EduVerse.Api.Data.AppDbContext>();
    gbDb.Database.EnsureCreated();
    await EduVerse.Api.Services.GradebookSetup.EnsureAsync(gbDb);
    Console.WriteLine("=== gradebook demo ===");
    Console.WriteLine(await EduVerse.Api.Services.GradebookSetup.SeedDemoAsync(gbDb));
    return;
}

// ---------- One-shot feedback demo data: dotnet run -- --feedback-demo ----------
if (args.Contains("--feedback-demo"))
{
    using var fbScope = app.Services.CreateScope();
    var fbDb = fbScope.ServiceProvider.GetRequiredService<EduVerse.Api.Data.AppDbContext>();
    fbDb.Database.EnsureCreated();
    await EduVerse.Api.Services.FeedbackSetup.EnsureAsync(fbDb);
    Console.WriteLine("=== feedback demo ===");
    Console.WriteLine(await EduVerse.Api.Services.FeedbackSetup.SeedDemoAsync(fbDb));
    return;
}

// ---------- Create the database and demo data on first run ----------
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
    await EduVerse.Api.Services.CalendarSetup.EnsureAsync(db);
    await EduVerse.Api.Services.LocationSetup.EnsureAsync(db);
    await EduVerse.Api.Services.FeedbackSetup.EnsureAsync(db);
    await EduVerse.Api.Services.GradebookSetup.EnsureAsync(db);
    await DbSeeder.SeedAsync(
        db,
        scope.ServiceProvider.GetRequiredService<PasswordService>(),
        scope.ServiceProvider.GetRequiredService<FileStorageService>());
}

app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "EduVerse API v1");
    c.RoutePrefix = "swagger";
});

// Serves wwwroot (css for the web UI). Does not affect /api routes.
app.UseStaticFiles();

app.UseCors("AllowAll");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
