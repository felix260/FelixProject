using System.Threading.RateLimiting; // 引入限流功能，限制一段时间内的请求次数。
using Felix.Api; // 引入项目自己的类型，例如管理员和任务实体。
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer; // 引入 JWT Bearer 登录认证。
using Microsoft.AspNetCore.Identity; // 引入密码哈希等身份管理功能。
using Microsoft.IdentityModel.Tokens; // 引入令牌签名和验证相关类型。
using NLog.Web; // 引入 NLog 与 ASP.NET Core 的集成。
using SqlSugar; // 引入 SqlSugar 数据库操作功能。

// 项目配置优先放在 appsettings.json 或环境变量中，不需要直接修改本文件。
// 环境变量中的双下划线（__）对应配置名称中的冒号（:）。
var builder = WebApplication.CreateBuilder(args); // 创建应用构建器，读取命令行参数和配置，准备注册服务。

// 使用 NLog 记录运行日志，具体输出位置和规则见 backend/nlog.config。
builder.Logging.ClearProviders(); // 移除框架默认日志提供程序。
builder.Host.UseNLog(); // 使用 nlog.config 中的规则输出日志。

// 必填：JWT 密钥。使用至少 32 字节的安全随机数据生成并转为 Base64。
// 本机调试从 .NET 用户机密读取 Security:JwtKey；也可通过环境变量 Security__JwtKey 提供。
// 不要把密钥写入代码或提交仓库；正式环境应妥善保存并在重启后保持不变。
// 本地启动任务使用临时密钥，重启后原有登录令牌会失效。
var encodedKey = builder.Configuration["Security:JwtKey"]; // 读取 Base64 格式的密钥；未配置时为 null。
byte[] key; // 声明一个字节数组，用于保存解码后的密钥。
try { key = Convert.FromBase64String(encodedKey ?? ""); } // 将 Base64 文本解码；?? 表示为空时使用后面的空字符串。
catch (FormatException) { throw new InvalidOperationException("Security:JwtKey must be Base64 encoded random bytes."); } // 格式不对时中止启动。
if (key.Length < 32) // 密钥解码后不足 32 字节，包括没有配置的情况。
    throw new InvalidOperationException("Set Security__JwtKey to at least 32 cryptographically random bytes encoded as Base64."); // 报错并中止启动。
// 以下 JWT 参数可在 appsettings.json 的 Security 节调整：签发方、接收方和有效期（分钟）。
// 有效期必须在 1～1440 分钟之间；默认值分别为 Felix.Api、Felix.Admin 和 60。
var issuer = builder.Configuration["Security:JwtIssuer"] ?? "Felix.Api"; // 读取令牌签发方；未设置则使用默认值。
var audience = builder.Configuration["Security:JwtAudience"] ?? "Felix.Admin"; // 读取令牌接收方；未设置则使用默认值。
var tokenMinutes = builder.Configuration.GetValue("Security:TokenMinutes", 60); // 读取登录令牌有效分钟数，默认 60。
if (tokenMinutes is < 1 or > 1440) throw new InvalidOperationException("Security:TokenMinutes must be between 1 and 1440."); // 有效期不在范围内时中止启动。
builder.Services.AddSingleton(new TokenSettings(key, issuer, audience, tokenMinutes)); // 注册一份令牌配置，供控制器等组件使用。

// SQLite 数据库路径可通过 Database:Path 配置，相对路径以 backend 项目目录为基准。
// 默认文件是 backend/data/felix.db，请定期备份。
var databasePath = builder.Configuration["Database:Path"] ?? "data/felix.db"; // 读取数据库路径，未配置则使用默认路径。
databasePath = Path.GetFullPath(databasePath, builder.Environment.ContentRootPath); // 将相对路径转换为以项目目录为基准的绝对路径。
Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!); // 如果数据库所在目录不存在则创建；! 表示这里确认路径不为空。
// 注册 SqlSugar：使用 SQLite，并在操作完成后自动关闭连接。
builder.Services.AddSingleton<ISqlSugarClient>(_ => new SqlSugarScope(new ConnectionConfig // 注册一个供应用复用的 SqlSugar 数据库客户端。
{
    ConnectionString = $"Data Source={databasePath}", // 告诉 SQLite 数据库文件的位置；$ 字符串可插入变量。
    DbType = DbType.Sqlite, // 指定数据库类型为 SQLite。
    IsAutoCloseConnection = true, // 数据库操作完成后自动关闭连接。
    InitKeyType = InitKeyType.Attribute // 根据实体类上的特性识别主键等信息。
}));
// 管理员密码使用 ASP.NET Core 密码哈希器保存，不保存明文密码。
builder.Services.AddSingleton<IPasswordHasher<Administrator>, PasswordHasher<Administrator>>(); // 注册管理员密码哈希器。
builder.Services.AddSingleton<IPasswordHasher<SystemUser>, PasswordHasher<SystemUser>>();
builder.Services.AddControllers(); // 注册控制器服务，使 Controllers 目录中的接口可以工作。
builder.Services.AddProblemDetails(); // 注册标准化的错误响应服务。

// 配置 JWT 登录认证：验证签名、签发方、接收方及令牌有效期。
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => // 使用 JWT Bearer 作为认证方式。
{
    options.MapInboundClaims = false; // 保留令牌中声明（如用户 ID）的原始名称。
    options.TokenValidationParameters = new TokenValidationParameters // 设置收到令牌时的验证规则。
    {
        ValidateIssuer = true, ValidIssuer = issuer, // 验证令牌签发方是否匹配。
        ValidateAudience = true, ValidAudience = audience, // 验证令牌接收方是否匹配。
        ValidateIssuerSigningKey = true, IssuerSigningKey = new SymmetricSecurityKey(key), // 使用配置的密钥验证签名。
        ValidateLifetime = true, ClockSkew = TimeSpan.FromSeconds(30), // 验证有效期，并允许 30 秒时钟误差。
        RequireExpirationTime = true, RequireSignedTokens = true, // 要求令牌包含过期时间并经过签名。
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256] // 只接受此处指定的签名算法。
    };
});
builder.Services.AddAuthorization(); // 注册授权服务，让受保护的接口可以检查用户身份和权限。
builder.Services.AddSingleton<IAuthorizationHandler, PermissionHandler>();
foreach (var code in new[] { "system.users", "system.departments", "system.roles", "system.menus", "system.dictionaries", "tasks.manage", "leave.access", "leave.approve" })
    builder.Services.AddAuthorizationBuilder().AddPolicy(code, policy => policy.RequireAuthenticatedUser().AddRequirements(new PermissionRequirement(code)));

// 开发环境允许跨域的前端地址配置在 appsettings.json 的 Cors:DevelopmentOrigins 中。
// 本策略只在开发环境启用；生产环境如需跨域，应单独配置并启用相应策略。
builder.Services.AddCors(options => options.AddPolicy("Development", policy => // 创建名为 Development 的跨域策略。
{
    var origins = builder.Configuration.GetSection("Cors:DevelopmentOrigins").Get<string[]>() ?? []; // 读取允许跨域访问的地址列表，未配置则为空列表。
    policy.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod(); // 对这些地址允许任意请求头和 HTTP 方法。
}));
// 登录限流：同一客户端 IP 每分钟最多 5 次，超出返回 HTTP 429。
// 当前限流仅在本进程内生效；多实例部署需要另行设计共享限流方案。
builder.Services.AddRateLimiter(options => // 注册请求限流功能。
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests; // 请求超过限制时返回状态码 429。
    options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter( // 定义登录限流策略，按固定时间窗口计数。
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown", // 按客户端 IP 分组；取不到时统一使用 unknown。
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 5, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })); // 每分钟允许 5 次，超出不排队。
});

// 配置请求处理顺序：异常处理、开发环境跨域、限流、认证、授权和控制器。
var app = builder.Build(); // 根据前面的配置创建应用。
app.UseExceptionHandler(); // 捕获未处理的异常，交给统一异常处理机制。
if (app.Environment.IsDevelopment()) app.UseCors("Development"); // 仅在开发环境启用上面的跨域策略。
app.UseRateLimiter(); // 启用请求限流；具体策略由接口上的配置选择。
app.UseAuthentication(); // 识别请求中的登录令牌，确定用户身份。
app.UseAuthorization(); // 根据接口的授权要求检查访问权限。
app.MapControllers(); // 将控制器里的路由映射为可访问的接口。

// 使用版本化迁移初始化或升级数据库；升级前应先备份正式数据。
var db = app.Services.GetRequiredService<ISqlSugarClient>(); // 从已注册的服务中取得数据库客户端。
DatabaseMigrations.Apply(db, app.Logger);

// 首次创建管理员时，同时通过环境变量提供 SeedAdmin__UserName 和 SeedAdmin__Password。
// 用户名最长 100 字符，密码为 6～256 字符；创建成功后移除这两个环境变量。
// 仅在数据库没有管理员时创建；修改环境变量不会重置已有账号密码。
var seedUser = builder.Configuration["SeedAdmin:UserName"]; // 读取首次创建管理员使用的用户名。
var seedPassword = builder.Configuration["SeedAdmin:Password"]; // 读取首次创建管理员使用的密码。
if (!db.Queryable<Administrator>().Any()) // 只在管理员表没有任何账号时尝试初始化。
{
    if (string.IsNullOrWhiteSpace(seedUser) != string.IsNullOrWhiteSpace(seedPassword)) // 检查是否只填了用户名或密码中的一项。
        throw new InvalidOperationException("Provide both SeedAdmin__UserName and SeedAdmin__Password, or neither."); // 只填一项时中止启动。
    if (!string.IsNullOrWhiteSpace(seedUser)) // 如果两项都已提供，则创建管理员。
    {
        seedUser = seedUser.Trim(); // 去掉用户名首尾空格。
        if (seedUser.Length > 100 || seedPassword!.Length is < 6 or > 256) // 校验用户名和密码长度；! 表示此处密码已确认非空。
            throw new InvalidOperationException("Seed administrator username must be at most 100 characters and password must contain 6–256 characters."); // 长度不符合要求时中止启动。
        var administrator = new Administrator { UserName = seedUser }; // 创建管理员对象，并设置用户名。
        administrator.PasswordHash = app.Services.GetRequiredService<IPasswordHasher<Administrator>>().HashPassword(administrator, seedPassword); // 对密码进行哈希，不将明文存入数据库。
        db.Insertable(administrator).ExecuteCommand(); // 将管理员记录写入 SQLite。
        var managedUser = new SystemUser { UserName = seedUser, DisplayName = seedUser, PasswordHash = administrator.PasswordHash, IsEnabled = true, CreatedAtUtc = DateTime.UtcNow };
        managedUser.Id = db.Insertable(managedUser).ExecuteReturnIdentity();
        var superAdmin = db.Queryable<SystemRole>().First(x => x.Code == "superadmin");
        db.Ado.ExecuteCommand("INSERT INTO UserRoles (UserId, RoleId) VALUES (@userId, @roleId)", new { userId = managedUser.Id, roleId = superAdmin.Id });
        app.Logger.LogInformation("Initial administrator created. Remove the seed credentials from the environment."); // 记录创建成功，提醒移除初始化凭据。
    }
    else app.Logger.LogWarning("No administrator exists. Configure SeedAdmin__UserName and SeedAdmin__Password and restart to create one."); // 两项都没填时仅记录警告，应用仍会启动。
}
app.Run(); // 启动 Web 服务并开始接收请求。

// Redis 连接配置见 appsettings.json 的 Redis:ConnectionString；当前仅用于健康检查，非启动必需项。
public sealed record TokenSettings(byte[] Key, string Issuer, string Audience, int TokenMinutes); // 定义令牌配置类型：密钥、签发方、接收方和有效期。