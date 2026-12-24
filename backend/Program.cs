using System.Threading.RateLimiting;
using Felix.Api;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using NLog.Web;
using SqlSugar;

var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Host.UseNLog();

// The key must be generated externally and supplied as Base64, never committed to source control.
var encodedKey = builder.Configuration["Security:JwtKey"];
byte[] key;
try { key = Convert.FromBase64String(encodedKey ?? ""); }
catch (FormatException) { throw new InvalidOperationException("Security:JwtKey must be Base64 encoded random bytes."); }
if (key.Length < 32)
    throw new InvalidOperationException("Set Security__JwtKey to at least 32 cryptographically random bytes encoded as Base64.");
var issuer = builder.Configuration["Security:JwtIssuer"] ?? "Felix.Api";
var audience = builder.Configuration["Security:JwtAudience"] ?? "Felix.Admin";
var tokenMinutes = builder.Configuration.GetValue("Security:TokenMinutes", 60);
if (tokenMinutes is < 1 or > 1440) throw new InvalidOperationException("Security:TokenMinutes must be between 1 and 1440.");
builder.Services.AddSingleton(new TokenSettings(key, issuer, audience, tokenMinutes));

var databasePath = builder.Configuration["Database:Path"] ?? "data/felix.db";
databasePath = Path.GetFullPath(databasePath, builder.Environment.ContentRootPath);
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
// SqlSugarScope manages per-context connections and is safe to register as a singleton.
builder.Services.AddSingleton<ISqlSugarClient>(_ => new SqlSugarScope(new ConnectionConfig
{
    ConnectionString = $"Data Source={databasePath}",
    DbType = DbType.Sqlite,
    IsAutoCloseConnection = true,
    InitKeyType = InitKeyType.Attribute
}));
builder.Services.AddSingleton<IPasswordHasher<Administrator>, PasswordHasher<Administrator>>();
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true, ValidIssuer = issuer,
        ValidateAudience = true, ValidAudience = audience,
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30),
        RequireExpirationTime = true, RequireSignedTokens = true,
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
    };
});
builder.Services.AddAuthorization();
builder.Services.AddCors(options => options.AddPolicy("Development", policy =>
{
    var origins = builder.Configuration.GetSection("Cors:DevelopmentOrigins").Get<string[]>() ?? [];
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod();
}));
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
});

var app = builder.Build();
app.UseExceptionHandler();
if (app.Environment.IsDevelopment()) app.UseCors("Development");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

var db = app.Services.GetRequiredService<ISqlSugarClient>();
db.CodeFirst.InitTables<Administrator, TaskItem>();
var seedUser = builder.Configuration["SeedAdmin:UserName"];
var seedPassword = builder.Configuration["SeedAdmin:Password"];
if (!db.Queryable<Administrator>().Any())
{
    if (string.IsNullOrWhiteSpace(seedUser) != string.IsNullOrWhiteSpace(seedPassword))
        throw new InvalidOperationException("Provide both SeedAdmin__UserName and SeedAdmin__Password, or neither.");
    if (!string.IsNullOrWhiteSpace(seedUser))
    {
        seedUser = seedUser.Trim();
        if (seedUser.Length > 100 || seedPassword!.Length is < 12 or > 256)
            throw new InvalidOperationException("Seed administrator username must be at most 100 characters and password must contain 12–256 characters.");
        var administrator = new Administrator { UserName = seedUser };
        administrator.PasswordHash = app.Services.GetRequiredService<IPasswordHasher<Administrator>>().HashPassword(administrator, seedPassword);
        db.Insertable(administrator).ExecuteCommand();
        app.Logger.LogInformation("Initial administrator created. Remove the seed credentials from the environment.");
    }
    else app.Logger.LogWarning("No administrator exists. Configure SeedAdmin__UserName and SeedAdmin__Password and restart to create one.");
}
app.Run();

public sealed record TokenSettings(byte[] Key, string Issuer, string Audience, int TokenMinutes);