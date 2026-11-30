using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;
using ChurchManager.Api.Data;
using ChurchManager.Api.Hubs;
using ChurchManager.Api.Interfaces;
using ChurchManager.Api.Middleware;
using ChurchManager.Api.Models;
using ChurchManager.Api.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Data.Sqlite;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 2_097_152); // 2 MB

var connectionString = Environment.GetEnvironmentVariable("CHURCHMANAGER_DB")
    ?? builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString))
{
    var configuredPath = Environment.GetEnvironmentVariable("CHURCHMANAGER_DB_PATH")
        ?? builder.Configuration["Database:Path"]
        ?? "data/churchmanager.db";

    var databasePath = Path.IsPathRooted(configuredPath)
        ? configuredPath
        : Path.Combine(builder.Environment.ContentRootPath, configuredPath);

    var databaseDirectory = Path.GetDirectoryName(databasePath);
    if (!string.IsNullOrWhiteSpace(databaseDirectory))
        Directory.CreateDirectory(databaseDirectory);

    var sqliteConnection = new SqliteConnectionStringBuilder
    {
        DataSource = databasePath,
        ForeignKeys = true,
        Cache = SqliteCacheMode.Shared,
        DefaultTimeout = 30
    };

    connectionString = sqliteConnection.ToString();
}

var jwtKey = Environment.GetEnvironmentVariable("JWT_KEY")
    ?? builder.Configuration["Jwt:Key"]
    ?? (builder.Environment.IsDevelopment() ? "LocalDevelopmentSecretKey-ChurchManager-2026-TccEtec-Secure!" : "");

var jwtIssuer = Environment.GetEnvironmentVariable("JWT_ISSUER") ?? builder.Configuration["Jwt:Issuer"] ?? "ChurchManager.Api";
var jwtAudience = Environment.GetEnvironmentVariable("JWT_AUDIENCE") ?? builder.Configuration["Jwt:Audience"] ?? "ChurchManager.Web";
var configuredFrontend = Environment.GetEnvironmentVariable("FRONTEND_ORIGIN") ?? builder.Configuration["FRONTEND_ORIGIN"] ?? "http://localhost:5173";

if (jwtKey.Length < 32)
    throw new InvalidOperationException("Configure JWT_KEY com pelo menos 32 caracteres.");

// Banco local SQLite. O arquivo é criado automaticamente na primeira execução.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(connectionString));

// Registro de Serviços de Domínio e Segurança
builder.Services.AddScoped<IPasswordHasher<AppUser>, PasswordHasher<AppUser>>();
builder.Services.AddScoped<IPasswordHasher<Church>, PasswordHasher<Church>>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IChurchNotificationService, ChurchNotificationService>();

// SignalR para atualizações em tempo real entre membros e administradores da mesma igreja
builder.Services.AddSignalR();

builder.Services.AddControllers();
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault();

        return new BadRequestObjectResult(new
        {
            message = errors ?? "Confira os campos obrigatórios e formatos informados."
        });
    };
});

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// CORS
var originCandidates = new[]
{
    "http://localhost:5173",
    "http://127.0.0.1:5173",
    "http://localhost:3000",
    "https://localhost", // Origem padrão do WebView Android (Capacitor).
    "capacitor://localhost",
    configuredFrontend,
};

var allowedOrigins = originCandidates
    .Where(x => !string.IsNullOrWhiteSpace(x))
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();

builder.Services.AddCors(options => options.AddPolicy("Frontend", policy =>
{
    policy.WithOrigins(allowedOrigins)
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials(); // Obrigatório para SignalR
}));

// Rate Limiting
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    var authLimit = builder.Environment.IsDevelopment() ? 1000 : 15;
    var loginLimit = builder.Environment.IsDevelopment() ? 1000 : 10;

    options.AddPolicy("Auth", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown-client",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
    options.AddPolicy("Login", context => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: context.Connection.RemoteIpAddress?.ToString() ?? "unknown-client",
        factory: _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = loginLimit,
            Window = TimeSpan.FromMinutes(2),
            QueueLimit = 0,
            AutoReplenishment = true
        }));
});

// Autenticação JWT com suporte a SignalR
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = jwtIssuer,
        ValidateAudience = true,
        ValidAudience = jwtAudience,
        ValidateLifetime = true,
        RequireExpirationTime = true,
        RequireSignedTokens = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30)
    };

    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hub/church"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        },
        OnTokenValidated = async context =>
        {
            var principal = context.Principal;
            var role = principal?.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

            if (!int.TryParse(principal?.FindFirstValue("church_id"), out var churchId))
            {
                context.Fail("Sessão sem igreja vinculada.");
                return;
            }

            using var scope = context.HttpContext.RequestServices.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            if (string.Equals(role, "Igreja", StringComparison.OrdinalIgnoreCase))
            {
                if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var institutionalId)
                    || institutionalId != -churchId)
                {
                    context.Fail("Sessão institucional inválida.");
                    return;
                }

                var activeChurch = await db.Churches.AsNoTracking()
                    .AnyAsync(church => church.Id == churchId && church.IsActive);

                if (!activeChurch) context.Fail("A instituição está inativa.");
                return;
            }

            if (!int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                context.Fail("Sessão sem usuário vinculado.");
                return;
            }

            var activeUser = await db.Users.AsNoTracking()
                .AnyAsync(user =>
                    user.Id == userId &&
                    user.ChurchId == churchId &&
                    user.IsActive &&
                    user.Role == role);

            if (!activeUser) context.Fail("A conta foi desativada ou teve suas permissões alteradas.");
        }
    };
});

builder.Services.AddAuthorization();

var app = builder.Build();

app.UseMiddleware<GlobalExceptionMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    if (!app.Environment.IsDevelopment()) context.Response.Headers["Strict-Transport-Security"] = "max-age=31536000";
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.Headers["Cache-Control"] = "no-store, max-age=0";
        context.Response.Headers["Pragma"] = "no-cache";
    }
    await next();
});

if (!app.Environment.IsDevelopment()) app.UseHsts();

app.UseRouting();
app.UseCors("Frontend");
app.UseRateLimiter();

app.UseSwagger();
app.UseSwaggerUI();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new
{
    status = "ok",
    service = "ChurchManager API",
    version = "2.0.0",
    database = "SQLite"
}));

app.MapGet("/health/ready", async (AppDbContext db, CancellationToken cancellationToken) =>
{
    try
    {
        var connected = await db.Database.CanConnectAsync(cancellationToken);
        return connected
            ? Results.Ok(new { status = "ok", database = "connected" })
            : Results.Json(new { status = "error", database = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
    catch
    {
        return Results.Json(new { status = "error", database = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapControllers();
app.MapHub<ChurchHub>("/hub/church");

// Cria o esquema local na primeira execução e insere dados fictícios de demonstração.
if (app.Configuration.GetValue<bool>("Database:AutoCreate"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var userHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<AppUser>>();
    var churchHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Church>>();

    try
    {
        await db.Database.EnsureCreatedAsync();

        if (app.Configuration.GetValue<bool>("Database:SeedDemoData"))
            await DatabaseSeeder.SeedAsync(db, userHasher, churchHasher, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogCritical(ex, "Falha ao inicializar o banco SQLite local.");
        throw;
    }
}

app.Run();

public partial class Program { }
